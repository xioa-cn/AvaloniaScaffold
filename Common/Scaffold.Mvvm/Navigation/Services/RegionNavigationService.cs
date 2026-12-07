using System.Runtime.CompilerServices;
using Scaffold.DiProvider.Attributes;
using Avalonia.Threading;
using Scaffold.Mvvm.Region;
using Scaffold.Mvvm.Region.Services;

namespace Scaffold.Mvvm.Navigation.Services;

/// <summary>UI 线程导航服务，支持异步离开确认、视图复用、生命周期和日志。</summary>
public sealed class RegionNavigationService : IRegionNavigationService {
    private readonly NavigationRegistry _registry;
    private readonly RegionNavigationJournal _journal;
    private readonly ConditionalWeakTable<object, NavigationRegistry.Registration> _targets = new();
    private IRegion? _region;
    public bool IsNavigating { get; private set; }
    public IRegion Region {
        get => _region ?? throw new InvalidOperationException("导航服务尚未绑定区域。");
        set {
            ArgumentNullException.ThrowIfNull(value);
            if (_region is not null && !ReferenceEquals(_region, value)) {
                throw new InvalidOperationException("同一导航服务不能在多个区域间共享。");
            }
            _region = value;
        }
    }
    public IRegionNavigationJournal Journal => _journal;
    public event EventHandler<RegionNavigationEventArgs>? Navigating;
    public event EventHandler<RegionNavigationEventArgs>? Navigated;
    public event EventHandler<RegionNavigationFailedEventArgs>? NavigationFailed;

    /// <summary>使用显式导航注册表创建服务；页面解析时通过 ScaffoldDiCollection 获取指定模块容器。</summary>
    /// <param name="registry">显式导航路由注册表，包含页面工厂和容器名称。</param>
    public RegionNavigationService(NavigationRegistry registry) {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _journal = new RegionNavigationJournal(this);
    }

    /// <summary>发起导航；请求必须在 UI 线程发起，确认回调可从其他线程返回。</summary>
    /// <param name="target">已注册路由的目标 URI，可包含查询参数。</param>
    /// <param name="navigationCallback">导航完成时调用一次的回调，接收成功、取消或失败结果。</param>
    /// <param name="navigationParameters">附加对象参数，追加到查询参数之后；null 表示不附加。</param>
    public void RequestNavigate(Uri target, Action<NavigationResult> navigationCallback, NavigationParameters? navigationParameters = null) =>
        Navigate(target, navigationCallback, navigationParameters, true);

    /// <summary>执行普通导航或日志重放；同一区域一次只接受一个未完成的请求。</summary>
    /// <param name="target">本次导航的完整目标 URI。</param>
    /// <param name="callback">导航完成回调，异常仍向调用者传播。</param>
    /// <param name="parameters">普通导航的附加参数，或日志重放时已经合并的完整参数。</param>
    /// <param name="record">true 表示普通导航并记录历史；false 表示日志重放，不重复解析查询参数或追加历史。</param>
    internal void Navigate(Uri target, Action<NavigationResult> callback, NavigationParameters? parameters, bool record) {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(callback);
        var context = new NavigationContext(this, target, parameters, parametersMerged: !record);
        if (IsNavigating) {
            callback(new NavigationResult(context, new InvalidOperationException("该区域已有导航正在等待完成。")));
            return;
        }
        IsNavigating = true;
        var completed = false;

        /// <summary>仅完成一次请求，并在回调前释放导航状态；用户回调异常不转换为第二次通知。</summary>
        void Complete(NavigationResult result) {
            if (completed) { return; }
            completed = true;
            IsNavigating = false;
            try {
                if (result.Error is not null) {
                    NavigationFailed?.Invoke(this, new RegionNavigationFailedEventArgs(context, result.Error, result));
                }
            } finally {
                callback(result);
            }
        }

        /// <summary>执行导航相关用户代码，异常转换为一次失败回调。</summary>
        void Execute(Action action) {
            try { action(); } catch (Exception error) when (!completed) { Complete(new NavigationResult(context, error)); }
        }

        Execute(() => {
            var region = Region;
            var registration = _registry.Get(target);
            var activeViews = region.ActiveViews.ToArray();
            var confirmations = activeViews.SelectMany(GetParticipants).OfType<IConfirmNavigationRequest>()
                .Distinct<IConfirmNavigationRequest>(ReferenceEqualityComparer.Instance).ToArray();
            Navigating?.Invoke(this, new RegionNavigationEventArgs(context));

            /// <summary>依次确认当前活动视图及其 DataContext，忽略同一确认者重复提交的结果。</summary>
            void Confirm(int index) {
                if (completed) { return; }
                if (index == confirmations.Length) {
                    if (region.ActiveViews.Count != activeViews.Length || activeViews.Any(active =>
                            !region.ActiveViews.Any(current => ReferenceEquals(current, active)))) {
                        throw new InvalidOperationException("等待导航确认期间，区域活动视图发生了变化。");
                    }
                    if (!_registry.Allows(target)) throw new UnauthorizedAccessException("没有访问该页面的权限。");
                    var view = FindTarget(region, registration, context);
                    if (view is INavigationButtonAuthorization secured) {
                        secured.PrepareButtonAuthorization(NavigationRegistry.ResolveProvider(registration.ContainerName));
                    }
                    foreach (var participant in activeViews.SelectMany(GetParticipants).OfType<INavigationAware>()
                                 .Distinct<INavigationAware>(ReferenceEqualityComparer.Instance)) {
                        participant.OnNavigatedFrom(context);
                    }
                    var alreadyPresent = region.Views.Any(item => ReferenceEquals(item, view));
                    if (!alreadyPresent) {
                        if (region is global::Scaffold.Mvvm.Region.Services.Region concrete) { concrete.Add(view, TargetName(target)); }
                        else { region.Add(view); }
                    }
                    try {
                        region.Activate(view);
                        foreach (var participant in GetParticipants(view).OfType<INavigationAware>()) {
                            if (participant is INavigationPageBinding binding && view is global::Avalonia.Controls.Control page) {
                                binding.BindPage(page);
                            }
                            participant.OnNavigatedTo(context);
                        }
                        Navigated?.Invoke(this, new RegionNavigationEventArgs(context));
                    } catch {
                        foreach (var current in region.ActiveViews.ToArray()) {
                            if (!activeViews.Any(active => ReferenceEquals(active, current))) { region.Deactivate(current); }
                        }
                        if (!alreadyPresent) { region.Remove(view); }
                        foreach (var previous in activeViews) {
                            if (!region.Views.Any(item => ReferenceEquals(item, previous))) { region.Add(previous); }
                            region.Activate(previous);
                        }
                        throw;
                    }
                    if (record) { _journal.Record(context); }
                    Complete(new NavigationResult(context, true));
                    return;
                }
                var resumed = 0;
                confirmations[index].ConfirmNavigationRequest(context, allowed => {
                    if (Interlocked.Exchange(ref resumed, 1) != 0) { return; }

                    /// <summary>将确认结果恢复到 UI 线程；已结束的请求不再改变区域。</summary>
                    void Resume() {
                        if (completed) { return; }
                        Execute(() => {
                            if (allowed) { Confirm(index + 1); }
                            else { Complete(new NavigationResult(context, false)); }
                        });
                    }

                    if (Dispatcher.UIThread.CheckAccess()) { Resume(); }
                    else { Dispatcher.UIThread.Post(Resume); }
                });
            }

            // 先退出当前 UI 调用栈，让转场遮罩有机会完成首帧绘制，再解析并挂载目标页面。
            Dispatcher.UIThread.Post(() => Execute(() => Confirm(0)), DispatcherPriority.Background);
        });
    }

    /// <summary>按注册身份和生命周期协议复用视图；没有候选时通过注册工厂解析。</summary>
    private object FindTarget(IRegion region, NavigationRegistry.Registration registration, NavigationContext context) {
        foreach (var view in region.Views) {
            var matches = _targets.TryGetValue(view, out var previous)
                ? ReferenceEquals(previous, registration)
                : !registration.VmDriven && registration.ViewType is not null && view.GetType() == registration.ViewType;
            if (matches && GetParticipants(view).OfType<INavigationAware>().All(participant => participant.IsNavigationTarget(context))) {
                if (!_targets.TryGetValue(view, out _)) { _targets.Add(view, registration); }
                return view;
            }
        }
        var created = registration.Resolve(candidate => {
            if (region.Views.Any(view => ReferenceEquals(view, candidate)))
                throw new InvalidOperationException("容器返回了拒绝复用的现有视图，请为需要多个实例的导航视图注册 Transient 生命周期。");
        });
        _targets.Remove(created);
        _targets.Add(created, registration);
        return created;
    }

    /// <summary>获取视图和 Avalonia DataContext 中的生命周期参与者，防止自身引用导致重复调用。</summary>
    private IEnumerable<object> GetParticipants(object view) {
        if (_targets.TryGetValue(view, out var route) && route.VmDriven && view is global::Avalonia.Controls.Control page) {
            if (page.DataContext is { } model) yield return model;
            yield break;
        }
        yield return view;
        if (view is IScaffoldDataContext context && context.GetDataContext() is { } dataContext && !ReferenceEquals(view, dataContext)) {
            yield return dataContext;
        }
    }

    /// <summary>提取不含查询和片段的导航名称。</summary>
    private static string TargetName(Uri target) {
        var text = target.OriginalString;
        var separator = text.IndexOfAny(['?', '#']);
        return separator < 0 ? text : text[..separator];
    }
}
