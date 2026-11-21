using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.Mvvm.Navigation;
using Scaffold.Mvvm.Navigation.Services;

namespace Scaffold.Mvvm.Region.Services;

/// <summary>管理独立区域集合；通过 ScaffoldDiCollection 按注册名称获取模块容器，不持有或创建 DI 容器。</summary>
public sealed partial class RegionManager : IRegionManager {
    private readonly NavigationRegistry _registry;
    private readonly Dictionary<string, List<NavigationRegistry.Registration>> _viewFactories = new(StringComparer.Ordinal);
    public IRegionCollection Regions { get; }

    /// <inheritdoc />
    public IReadOnlyList<PageRegistration> GetRegisteredModuleRoutes() => _registry.GetModulePages();

    /// <summary>使用共享导航注册表创建管理器，页面解析时再按名称获取现有容器。</summary>
    /// <param name="registry">共享的导航路由注册表，包含路由对应的页面工厂及模块容器名称。</param>
    public RegionManager(NavigationRegistry registry) {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        Regions = new RegionCollection(PopulateRegion);
    }

    /// <summary>创建共享导航注册表、但区域和延迟视图注册相互隔离的管理器。</summary>
    /// <returns>新的局部区域管理器，不创建新的 DI 容器。</returns>
    public IRegionManager CreateRegionManager() => new RegionManager(_registry);

    /// <summary>创建并注册单活动视图区域，为其分配专属导航服务与历史记录。</summary>
    /// <param name="regionName">当前管理器内唯一的区域名称，应与页面宿主的 RegionName 对应。</param>
    /// <returns>已注册并加载延迟视图的区域实例。</returns>
    public IRegion CreateRegion(string regionName) {
        Dispatcher.UIThread.VerifyAccess();
        var region = new Region(new RegionNavigationService(_registry));
        Regions.Add(regionName, region);
        return region;
    }

    /// <summary>将指定模块容器中已注册的类型关联到区域，不使用 Activator 或反射构造。</summary>
    /// <param name="regionName">页面挂载区域的名称，不是导航路由名。</param>
    /// <param name="viewType">已在目标容器中注册的页面类型。</param>
    /// <param name="containerName">构建子容器时使用的 ContainerName；只有与 ModuleName 一致时才能传模块名。null 按 ServiceProvider(null) 获取父容器，模块页面应显式指定名称。</param>
    public void RegisterViewWithRegion(string regionName, Type viewType, string? containerName = null) {
        ArgumentNullException.ThrowIfNull(viewType);
        RegisterViewWithRegion(regionName, provider => provider.GetRequiredService(viewType), containerName);
    }

    /// <summary>注册无参视图工厂；指定模块容器用于生成式 DataContext 初始化。</summary>
    /// <param name="regionName">页面加入的区域名称；不存在时延迟执行工厂。</param>
    /// <param name="getView">返回非 null 页面对象的无参工厂。</param>
    /// <param name="containerName">页面上下文所属子容器的注册名；null 按 ServiceProvider(null) 获取父容器。</param>
    public void RegisterViewWithRegion(string regionName, Func<object> getView, string? containerName = null) {
        ArgumentNullException.ThrowIfNull(getView);
        RegisterViewWithRegion(regionName, _ => getView(), containerName);
    }

    /// <summary>注册区域视图工厂；在区域创建时解析指定模块容器，不回退到主容器。</summary>
    /// <param name="regionName">页面加入的区域名称；区域已存在时立即执行工厂。</param>
    /// <param name="getView">接收目标容器并返回非 null 页面对象的工厂。</param>
    /// <param name="containerName">页面与 ViewModel 所属的子容器 ContainerName；null 获取父容器，指定名称不存在时直接报错。</param>
    public void RegisterViewWithRegion(string regionName, Func<IServiceProvider, object> getView, string? containerName = null) {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentException.ThrowIfNullOrWhiteSpace(regionName);
        ArgumentNullException.ThrowIfNull(getView);
        if (containerName is not null) { ArgumentException.ThrowIfNullOrWhiteSpace(containerName); }
        var registration = new NavigationRegistry.Registration(getView, containerName, null);
        if (Regions.ContainsRegionWithName(regionName)) { AddFactoryView(Regions[regionName], registration); }
        if (!_viewFactories.TryGetValue(regionName, out var factories)) {
            factories = new List<NavigationRegistry.Registration>();
            _viewFactories.Add(regionName, factories);
        }
        factories.Add(registration);
    }

    /// <summary>向指定区域发起导航；区域不存在时返回 false，并通过回调返回失败结果。</summary>
    /// <param name="regionName">当前管理器中已创建的目标区域名称。</param>
    /// <param name="target">已注册的导航路由 URI，可携带查询参数。</param>
    /// <param name="navigationCallback">接收最终导航结果的回调；导航确认可能异步完成。</param>
    /// <param name="parameters">追加在查询参数之后的对象参数，保留同名多值；null 表示不附加。</param>
    /// <returns>是否找到区域，不表示导航是否成功。</returns>
    public bool RequestNavigate(string regionName, Uri target, Action<NavigationResult> navigationCallback, NavigationParameters? parameters = null) {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(navigationCallback);
        if (!Regions.ContainsRegionWithName(regionName)) {
            var service = new RegionNavigationService(_registry);
            navigationCallback(new NavigationResult(new NavigationContext(service, target, parameters),
                new KeyNotFoundException($"区域 '{regionName}' 未注册。")));
            return false;
        }
        Regions[regionName].RequestNavigate(target, navigationCallback, parameters);
        return true;
    }

    /// <summary>以相对或绝对 URI 字符串发起导航，返回值表示是否找到区域，而非导航是否成功。</summary>
    /// <param name="regionName">当前管理器中已创建的目标区域名称。</param>
    /// <param name="target">导航路由字符串，可带查询参数，不是页面类型名称或模块容器名称。</param>
    /// <param name="navigationCallback">接收导航成功、取消或失败结果的回调。</param>
    /// <param name="parameters">附加的对象参数；null 表示只使用 URI 查询参数。</param>
    /// <returns>是否找到区域，最终结果以回调为准。</returns>
    public bool RequestNavigate(string regionName, string target, Action<NavigationResult> navigationCallback, NavigationParameters? parameters = null) =>
        RequestNavigate(regionName, new Uri(target, UriKind.RelativeOrAbsolute), navigationCallback, parameters);

    public Task<NavigationResult> RequestNavigateAsync(string regionName, string target, NavigationParameters? parameters = null) =>
        RequestNavigateAsync(regionName, new Uri(target, UriKind.RelativeOrAbsolute), parameters);

    public async Task<NavigationResult> RequestNavigateAsync(string regionName, Uri target, NavigationParameters? parameters = null) {
        var completion = new TaskCompletionSource<NavigationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        await Dispatcher.UIThread.InvokeAsync(() => {
            RequestNavigate(regionName, target, result => completion.TrySetResult(result), parameters);
        }, DispatcherPriority.Background);
        return await completion.Task.ConfigureAwait(false);
    }

    /// <summary>使用指定模块容器初始化视图的生成式 DataContext 后加入区域，不创建新容器。</summary>
    /// <param name="regionName">页面将加入的已注册区域名称。</param>
    /// <param name="view">已创建的页面对象；重复添加同一实例时不再次初始化。</param>
    /// <param name="containerName">初始化 DataContext 所需的子容器 ContainerName；null 按 ServiceProvider(null) 获取父容器。</param>
    public void AddToRegion(string regionName, object view, string? containerName = null) {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentNullException.ThrowIfNull(view);
        var region = Regions[regionName];
        if (region.Views.Any(item => ReferenceEquals(item, view))) { return; }
        var provider = NavigationRegistry.ResolveProvider(containerName);
        if (view is IScaffoldDataContext context) { context.SetDataContext(provider); }
        region.Add(view);
    }

    /// <summary>区域注册时加载预先登记的视图工厂。</summary>
    /// <param name="region">刚注册的区域，根据其 Name 查找延迟页面注册。</param>
    private void PopulateRegion(IRegion region) {
        if (_viewFactories.TryGetValue(region.Name, out var factories)) {
            foreach (var factory in factories.ToArray()) { AddFactoryView(region, factory); }
        }
    }

    /// <summary>使用注册记录中的模块容器创建页面并初始化 DataContext，与导航注册共用解析规则。</summary>
    /// <param name="region">接收页面的目标区域。</param>
    /// <param name="registration">保存页面工厂及模块容器名称的注册记录。</param>
    private void AddFactoryView(IRegion region, NavigationRegistry.Registration registration) {
        var view = registration.Resolve();
        if (region.Views.Any(item => ReferenceEquals(item, view))) { return; }
        region.Add(view);
    }
}
