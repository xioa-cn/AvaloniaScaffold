using Avalonia.Controls;
using Avalonia;
using Avalonia.Headless;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.DiProvider.Attributes;
using Scaffold.Mvvm.Navigation;
using Scaffold.Mvvm.Navigation.Services;
using Scaffold.Mvvm.Region.Services;

internal static class NavigationModelHostChecks {
    /// <summary>验证参数 API、日志多值快照、宿主生命周期和模块容器页面解析。</summary>
    public static void Run() {
        AppBuilder.Configure<Application>().UseHeadless(new AvaloniaHeadlessPlatformOptions()).SetupWithoutStarting();
        var parameters = new NavigationParameters("?tag=one&tag=two&number=42&empty=&escaped=%E4%B8%AD%E6%96%87&plus=a+b");
        Require(parameters.Count == 6 && parameters.GetValues<string>("tag").SequenceEqual(new[] { "one", "two" }), "duplicate query values");
        Require(parameters.GetValue<int>("number") == 42 && parameters.TryGetValue<int>("number", out var number) && number == 42, "typed conversion");
        Require(parameters.GetValue<string>("missing") is null && !parameters.TryGetValue<int>("tag", out _), "missing or invalid conversion");
        Require(new NavigationParameters(parameters.ToString()).GetValue<string>("plus") == "a+b", "query round trip");
        parameters.Add("null", null);
        Require(parameters.TryGetValue("null", out var empty) && empty is null, "null parameter exists");
        Console.WriteLine("PASS PrismStyleNavigationParameters");

        using var root = (ServiceProvider)SharedRegionChecks.CreateParentServices().BuildServiceProviderAndOpenChild();
        var manager = root.GetRequiredService<RegionManager>();
        var registry = root.GetRequiredService<INavigationService>();
        manager.RegisterViewWithRegion("page", typeof(Page), "PageModule");
        var childServices = new ServiceCollection();
        childServices.AddTransient<Page>(_ => new Page());
        using var child = (ServiceProvider)childServices.BuildChildServiceProvider("PageModule");
        Require(root.GetService<Page>() is null, "page absent from parent");

        var host = new ContentControl();
        RegionManager.SetRegionName(host, "page");
        Require(!manager.Regions.ContainsRegionWithName("page"), "defer until logical attachment");
        var logicalRoot = new Window { Content = host };
        Require(host.Content is Page { Provider: var provider } && ReferenceEquals(provider, child), "host resolves module page and DataContext");
        logicalRoot.Content = null;
        Require(!manager.Regions.ContainsRegionWithName("page") && host.Content is null, "detach unregisters and clears content");
        logicalRoot.Content = host;
        Require(host.Content is Page, "reattach repopulates page");
        RegionManager.SetRegionName(host, null);
        Require(!manager.Regions.ContainsRegionWithName("page") && host.Content is null, "clear region name");
        Console.WriteLine("PASS ModulePageContentHostLifecycle");

        manager.CreateRegion("factory");
        IServiceProvider? factoryProvider = null;
        manager.RegisterViewWithRegion("factory", services => {
            factoryProvider = services;
            return services.GetRequiredService<Page>();
        }, "PageModule");
        Require(ReferenceEquals(factoryProvider, child), "factory receives module container");
        var direct = new Page();
        manager.AddToRegion("factory", direct, "PageModule");
        Require(ReferenceEquals(direct.Provider, child), "existing page DataContext uses module container");
        try {
            manager.RegisterViewWithRegion("factory", typeof(Page), "MissingModule");
            throw new Exception("missing module silently fell back");
        } catch (InvalidOperationException error) when (error.Message.Contains("MissingModule")) { }
        Console.WriteLine("PASS ModulePageFactoriesAndMissingContainer");

        registry.Register("page", typeof(Page), "PageModule");
        registry.Register("other", _ => new Page(), "PageModule");
        var region = manager.CreateRegion("history");
        NavigationResult? result = null;
        region.RequestNavigate(new Uri("page?tag=query", UriKind.Relative), value => result = value, new NavigationParameters { { "tag", "object" } });
        Require(result?.Result == true && result.Context.Parameters.Count == 2, "merged context");
        region.RequestNavigate(new Uri("other", UriKind.Relative), value => result = value);
        region.NavigationService.Journal.GoBack(value => result = value);
        Require(result?.Context.Parameters.Count == 2 && region.NavigationService.Journal.CurrentEntry?.Parameters.Count == 2, "journal does not duplicate queries");
        var errorResult = new NavigationResult(result!.Context, new Exception("failure"));
        Require(errorResult.Result == false && errorResult.Error is not null, "failure status");
        Require(new NavigationResult(result.Context, (bool?)null).Result is null, "nullable result");
        Console.WriteLine("PASS NavigationResultAndMultiValueJournal");

        var scope = manager.CreateRegionManager();
        RegionManager.SetRegionManager(logicalRoot, scope);
        RegionManager.SetRegionName(host, "scoped");
        Require(scope.Regions.ContainsRegionWithName("scoped") && !manager.Regions.ContainsRegionWithName("scoped"), "inherited scoped manager");
        RegionManager.SetRegionName(host, "renamed");
        Require(!scope.Regions.ContainsRegionWithName("scoped") && scope.Regions.ContainsRegionWithName("renamed"), "rename mount");
        logicalRoot.Content = null;
        var items = new ItemsControl();
        RegionManager.SetRegionName(items, "items");
        logicalRoot.Content = items;
        var itemsRegion = scope.Regions["items"];
        itemsRegion.Add(new Page());
        Require(items.Items.Count == 1, "items host displays region views");
        logicalRoot.Content = null;
        Require(items.ItemsSource is null && !scope.Regions.ContainsRegionWithName("items"), "items cleanup");
        Console.WriteLine("PASS ScopedRegionManagerAndItemsHost");

        var list = new ListBox();
        RegionManager.SetRegionName(list, "selection");
        logicalRoot.Content = list;
        var selection = scope.Regions["selection"];
        var first = new Page();
        var second = new Page();
        selection.Add(first);
        selection.Add(second);
        list.SelectedItem = second;
        Require(ReferenceEquals(selection.ActiveViews[0], second), "selection activates page");
        selection.Activate(first);
        Require(ReferenceEquals(list.SelectedItem, first), "activation selects page");
        logicalRoot.Content = null;
        Require(list.ItemsSource is null && !scope.Regions.ContainsRegionWithName("selection"), "selection host cleanup");
        Console.WriteLine("PASS SelectingHostSynchronization");

        var contextOnly = new InterfaceView();
        registry.Register("interface", _ => contextOnly, "PageModule");
        region.RequestNavigate(new Uri("interface", UriKind.Relative), value => result = value);
        Require(result?.Result == true && contextOnly.Model.Entered == 1 && ReferenceEquals(contextOnly.Provider, child), "interface context receives lifecycle");
        region.RequestNavigate(new Uri("other", UriKind.Relative), value => result = value);
        Require(contextOnly.Model.Left == 1 && !region.Views.Contains(contextOnly), "interface context controls lifetime");
        Console.WriteLine("PASS InterfaceOnlyDataContextLifecycleAndLifetime");
        logicalRoot.Close();
    }

    /// <summary>断言失败时提供检查名称。</summary>
    private static void Require(bool condition, string message) {
        if (!condition) { throw new Exception("Navigation model/host check failed: " + message); }
    }

    private sealed class Page : ContentControl, IScaffoldDataContext {
        public IServiceProvider? Provider { get; private set; }

        /// <summary>记录页面 DataContext 使用的解析容器。</summary>
        public void SetDataContext(IServiceProvider serviceProvider) => Provider = serviceProvider;

        /// <summary>返回页面实际的数据上下文。</summary>
        public object? GetDataContext() => DataContext;
    }

    private sealed class InterfaceView : IScaffoldDataContext {
        public ContextModel Model { get; } = new();
        public IServiceProvider? Provider { get; private set; }

        /// <summary>记录页面使用的模块容器。</summary>
        public void SetDataContext(IServiceProvider serviceProvider) => Provider = serviceProvider;

        /// <summary>通过接口提供上下文，无需 Avalonia 基类或 DataContext 属性。</summary>
        public object GetDataContext() => Model;
    }

    private sealed class ContextModel : NavigationAware {
        public int Entered { get; private set; }
        public int Left { get; private set; }
        public override bool KeepAlive => false;

        /// <summary>记录通过接口分派的进入通知。</summary>
        public override void OnNavigatedTo(NavigationContext navigationContext) => Entered++;

        /// <summary>记录通过接口分派的离开通知。</summary>
        public override void OnNavigatedFrom(NavigationContext navigationContext) => Left++;
    }
}
