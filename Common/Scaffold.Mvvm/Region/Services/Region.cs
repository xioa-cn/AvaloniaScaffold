using Avalonia;
using Avalonia.Threading;
using Scaffold.Mvvm.Navigation;
using Scaffold.DiProvider.Attributes;

namespace Scaffold.Mvvm.Region.Services;

/// <summary>单活动视图区域；只管理视图引用，不释放 DI 容器拥有的实例。</summary>
public sealed class Region : IRegion {
    private readonly ViewsCollection _views = new();
    private readonly ViewsCollection _activeViews = new();
    private readonly Dictionary<string, object> _namedViews = new(StringComparer.Ordinal);
    private IRegionNavigationService _navigationService = null!;
    public string Name { get; set; } = "";
    public IViewsCollection Views => _views;
    public IViewsCollection ActiveViews => _activeViews;
    public IRegionBehaviorCollection Behaviors { get; }
    public IRegionNavigationService NavigationService {
        get => _navigationService;
        set {
            ArgumentNullException.ThrowIfNull(value);
            value.Region = this;
            _navigationService = value;
        }
    }

    /// <summary>创建区域并绑定专属导航服务，导航服务不应在多个区域间共享。</summary>
    public Region(IRegionNavigationService navigationService) {
        Behaviors = new RegionBehaviorCollection(this);
        NavigationService = navigationService;
    }

    /// <summary>添加视图，默认使用 Avalonia Name 或类型名称作为可选查询名称。</summary>
    public void Add(object view) {
        ArgumentNullException.ThrowIfNull(view);
        Add(view, view is StyledElement { Name: { Length: > 0 } name } ? name : view.GetType().Name);
    }

    /// <summary>添加视图并指定查询名称，同名时 GetView 返回最早添加的实例。</summary>
    public void Add(object view, string viewName) {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentNullException.ThrowIfNull(view);
        ArgumentException.ThrowIfNullOrWhiteSpace(viewName);
        if (_views.Contains(view)) { return; }
        _views.Add(view);
        _namedViews.TryAdd(viewName, view);
    }

    /// <summary>移除视图、活动状态与名称映射，不调用 Dispose。</summary>
    public void Remove(object view) {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentNullException.ThrowIfNull(view);
        _activeViews.Remove(view);
        _views.Remove(view);
        foreach (var name in _namedViews.Where(pair => ReferenceEquals(pair.Value, view)).Select(pair => pair.Key).ToArray()) {
            _namedViews.Remove(name);
        }
    }

    /// <summary>激活已添加的视图，并取消其他视图的活动状态。</summary>
    public void Activate(object view) {
        Dispatcher.UIThread.VerifyAccess();
        if (!_views.Contains(view)) { throw new InvalidOperationException("激活前必须先将视图加入区域。"); }
        foreach (var active in _activeViews.ToArray()) {
            if (!ReferenceEquals(active, view)) { Deactivate(active); }
        }
        _activeViews.Add(view);
    }

    /// <summary>取消活动状态；视图或其 DataContext 声明 KeepAlive=false 时同时移出区域。</summary>
    public void Deactivate(object view) {
        Dispatcher.UIThread.VerifyAccess();
        if (!_activeViews.Contains(view)) { return; }
        _activeViews.Remove(view);
        var lifetime = view as IRegionMemberLifetime ?? (view as IScaffoldDataContext)?.GetDataContext() as IRegionMemberLifetime;
        if (lifetime is { KeepAlive: false }) { Remove(view); }
    }

    /// <summary>按名称获取视图；不存在时抛出 KeyNotFoundException。</summary>
    public object GetView(string viewName) => _namedViews[viewName];

    /// <summary>将导航请求交给区域专属导航服务。</summary>
    public void RequestNavigate(Uri target, Action<NavigationResult> navigationCallback, NavigationParameters? navigationParameters = null) =>
        NavigationService.RequestNavigate(target, navigationCallback, navigationParameters);
}
