using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.DiProvider.Attributes;
using Scaffold.Mvvm.Navigation;
using Scaffold.Mvvm.Navigation.Services;
using Scaffold.Mvvm.Region;
using Scaffold.Mvvm.Region.Services;

internal static class NavigationRegionChecks {
    /// <summary>验证区域导航、生命周期、日志、集合以及现有容器解析规则。</summary>
    public static void Run() {
        var services = new ServiceCollection();
        services.AddScaffoldRegions();
        using var provider = (ServiceProvider)services.BuildServiceProviderAndOpenChild();
        var manager = provider.GetRequiredService<RegionManager>();
        var registry = provider.GetRequiredService<INavigationService>();
        Require(ReferenceEquals(registry, provider.GetRequiredService<NavigationRegistry>()), "local navigation interface alias");
        var events = new List<string>();
        var first = new View("first", events);
        var second = new View("second", events);
        registry.Register("first", _ => first);
        registry.Register("second", _ => second);
        var region = manager.CreateRegion("main");
        NavigationResult? result = null;
        region.RequestNavigate(new Uri("first?query=hello+world", UriKind.Relative), value => result = value);
        Require(result?.Result == true && result.Context.Parameters.GetValue<string>("query") == "hello+world", "query and result");
        region.RequestNavigate(new Uri("second", UriKind.Relative), value => result = value);
        Require(events.SequenceEqual(new[] { "first.to", "first.confirm", "first.from", "second.to" }), "lifecycle order");
        Require(region.ActiveViews.Count == 1 && ReferenceEquals(region.ActiveViews[0], second), "single active view");
        var journal = region.NavigationService.Journal;
        Require(journal.CanGoBack, "back available");
        journal.GoBack(value => result = value);
        Require(result?.Result == true && ReferenceEquals(region.ActiveViews[0], first) && journal.CanGoForward, "back reuses view");
        journal.GoForward(value => result = value);
        Require(result?.Result == true && ReferenceEquals(region.ActiveViews[0], second), "forward");
        Console.WriteLine("PASS RegionLifecycleReuseAndJournal");

        second.Allow = false;
        journal.GoBack(value => result = value);
        Require(result?.Result == false && journal.CurrentEntry?.Uri.OriginalString == "second", "cancelled journal position");
        second.Allow = true;
        second.Delay = true;
        var callbacks = 0;
        region.RequestNavigate(new Uri("first", UriKind.Relative), value => { result = value; callbacks++; });
        Require(callbacks == 0, "asynchronous confirmation");
        region.RequestNavigate(new Uri("first", UriKind.Relative), value => result = value);
        Require(result?.Error is InvalidOperationException && callbacks == 0, "concurrent request rejected");
        second.Continuation!(true);
        second.Continuation!(true);
        Require(callbacks == 1 && ReferenceEquals(region.ActiveViews[0], first), "continuation exactly once");
        second.Delay = false;
        Require(!journal.CanGoForward, "new navigation removes forward history");
        Console.WriteLine("PASS RegionConfirmationCancellationAndConcurrency");

        first.Delay = true;
        callbacks = 0;
        region.RequestNavigate(new Uri("second", UriKind.Relative), value => { result = value; callbacks++; });
        Task.Run(() => first.Continuation!(false)).GetAwaiter().GetResult();
        Require(callbacks == 0, "background confirmation marshalled to UI");
        Dispatcher.UIThread.RunJobs();
        Require(callbacks == 1 && result?.Result == false && ReferenceEquals(region.ActiveViews[0], first), "background cancellation callback");
        first.Delay = false;
        Console.WriteLine("PASS BackgroundConfirmationReturnsToUiThread");

        var failures = 0;
        region.NavigationService.NavigationFailed += (_, _) => failures++;
        region.RequestNavigate(new Uri("unknown", UriKind.Relative), value => result = value);
        Require(result?.Error is KeyNotFoundException && failures == 1, "unknown route failure");
        registry.Register("throws", _ => throw new InvalidOperationException("factory"));
        region.RequestNavigate(new Uri("throws", UriKind.Relative), value => result = value);
        Require(result?.Error is InvalidOperationException && failures == 2, "factory failure");
        var broken = new View("broken", events) { ThrowOnEnter = true };
        registry.Register("broken", _ => broken);
        region.RequestNavigate(new Uri("broken", UriKind.Relative), value => result = value);
        Require(result?.Error is InvalidOperationException && ReferenceEquals(region.ActiveViews[0], first) &&
            journal.CurrentEntry?.Uri.OriginalString == "first", "failed activation restores view and history");
        Require(!manager.RequestNavigate("missing", "first", value => result = value) && result?.Error is KeyNotFoundException, "missing region");
        Console.WriteLine("PASS RegionFailureAndActivationRollback");

        first.Keep = false;
        region.RequestNavigate(new Uri("second", UriKind.Relative), value => result = value);
        Require(!region.Views.Any(view => ReferenceEquals(view, first)), "keep alive false");
        var notifications = 0;
        region.Views.CollectionChanged += (_, _) => notifications++;
        var extra = new object();
        region.Add(extra);
        region.Remove(extra);
        Require(notifications == 2, "observable collection");
        var behavior = new Behavior();
        region.Behaviors.Add("behavior", behavior);
        region.Behaviors.Remove("behavior");
        Require(behavior.Attached == 1 && behavior.Disposed == 1, "behavior attach and dispose");
        Console.WriteLine("PASS RegionLifetimeCollectionsAndBehaviors");

        var delayedView = new object();
        manager.RegisterViewWithRegion("later", () => delayedView);
        var later = manager.CreateRegion("later");
        Require(ReferenceEquals(later.Views[0], delayedView), "deferred view registration");
        var isolated = manager.CreateRegionManager();
        Require(!isolated.Regions.ContainsRegionWithName("later"), "isolated region manager");
        Console.WriteLine("PASS DeferredViewsAndIsolatedRegionManagers");

        var childServices = new ServiceCollection();
        var keyedView = new DataContextView();
        childServices.AddKeyedSingleton("view", keyedView);
        using var root = (ServiceProvider)SharedRegionChecks.CreateParentServices().BuildServiceProviderAndOpenChild();
        using var child = (ServiceProvider)childServices.BuildChildServiceProvider("navigation-tests");
        registry.Register("keyed", typeof(DataContextView), "navigation-tests", "view");
        region.RequestNavigate(new Uri("keyed", UriKind.Relative), value => result = value);
        Require(result?.Result == true && ReferenceEquals(region.ActiveViews[0], keyedView) &&
            ReferenceEquals(keyedView.Provider, child), "named child and keyed service");
        var dataContext = new View("vm", events);
        keyedView.DataContext = dataContext;
        region.RequestNavigate(new Uri("second", UriKind.Relative), value => result = value);
        Require(events.Contains("vm.confirm") && events.Contains("vm.from"), "DataContext lifecycle");
        Console.WriteLine("PASS ExistingChildContainerKeyedResolutionAndDataContext");

        var customParameters = new NavigationParameters { ["tab"] = "explicit", ["number"] = 7 };
        region.RequestNavigate(new Uri("first?tab=query&encoded=%E4%B8%AD%E6%96%87", UriKind.Relative), value => result = value, customParameters);
        Require(result?.Result == true && result.Context.Parameters.GetValues<string>("tab").SequenceEqual(new[] { "query", "explicit" }) &&
            result.Context.Parameters.GetValue<string>("encoded") == "中文" && result.Context.Parameters.GetValue<int>("number") == 7,
            "typed and explicit query parameters");
        result!.Context.Parameters["number"] = 999;
        Require(journal.CurrentEntry!.Parameters.GetValue<int>("number") == 7, "journal parameter snapshot");
        var callbackCalls = 0;
        try {
            region.RequestNavigate(new Uri("second", UriKind.Relative), _ => {
                callbackCalls++;
                throw new ApplicationException("callback");
            });
            throw new Exception("Expected user callback exception");
        } catch (ApplicationException) { }
        Require(callbackCalls == 1 && !((RegionNavigationService)region.NavigationService).IsNavigating, "callback exceptions do not duplicate completion");
        journal.Clear();
        Require(journal.CurrentEntry is null && !journal.CanGoBack && !journal.CanGoForward, "clear history");
        Console.WriteLine("PASS ParameterSnapshotsAndCallbackExceptionSafety");
    }

    /// <summary>失败时终止检查并输出具体条件。</summary>
    private static void Require(bool condition, string message) {
        if (!condition) { throw new Exception("Navigation check failed: " + message); }
    }

    private sealed class View(string name, List<string> events) : NavigationAware {
        public bool Allow { get; set; } = true;
        public bool Delay { get; set; }
        public bool Keep { get; set; } = true;
        public bool ThrowOnEnter { get; set; }
        public Action<bool>? Continuation { get; private set; }
        public override bool KeepAlive => Keep;

        /// <summary>记录确认请求，可立即返回也可暂存回调。</summary>
        public override void ConfirmNavigationRequest(NavigationContext navigationContext, Action<bool> continuationCallback) {
            events.Add(name + ".confirm");
            Continuation = continuationCallback;
            if (!Delay) { continuationCallback(Allow); }
        }

        /// <summary>记录离开通知。</summary>
        public override void OnNavigatedFrom(NavigationContext navigationContext) => events.Add(name + ".from");

        /// <summary>记录进入通知或模拟生命周期失败。</summary>
        public override void OnNavigatedTo(NavigationContext navigationContext) {
            if (ThrowOnEnter) { throw new InvalidOperationException("enter"); }
            events.Add(name + ".to");
        }
    }

    private sealed class DataContextView : StyledElement, IScaffoldDataContext {
        public IServiceProvider? Provider { get; private set; }

        /// <summary>记录用于初始化 DataContext 的容器。</summary>
        public void SetDataContext(IServiceProvider serviceProvider) => Provider = serviceProvider;

        /// <summary>通过统一接口返回用于生命周期通知的数据上下文。</summary>
        public object? GetDataContext() => DataContext;
    }

    private sealed class Behavior : RegionBehavior, IDisposable {
        public int Attached { get; private set; }
        public int Disposed { get; private set; }

        /// <summary>记录附加次数。</summary>
        protected override void OnAttach() => Attached++;

        /// <summary>记录解除订阅次数。</summary>
        public void Dispose() => Disposed++;
    }
}
