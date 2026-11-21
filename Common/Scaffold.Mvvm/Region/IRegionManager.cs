using Scaffold.Mvvm.Navigation;

namespace Scaffold.Mvvm.Region;

public interface IRegionManager
{
    IRegionCollection Regions { get; }
    /// <summary>获取当前可按名称导航的模块页面注册快照，不创建页面或区域。</summary>
    IReadOnlyList<PageRegistration> GetRegisteredModuleRoutes();
    /// <summary>创建并注册区域，页面解析时按注册名称查找现有模块容器。</summary>
    /// <param name="regionName">当前管理器内唯一的区域名称，与页面挂载点的 RegionName 一致。</param>
    /// <returns>已注册的区域实例，包含独立的导航服务和历史记录。</returns>
    IRegion CreateRegion(string regionName);
    /// <summary>创建区域集合独立、共享导航注册表的区域管理器。</summary>
    /// <returns>拥有独立区域集合的管理器，不创建或持有服务容器。</returns>
    IRegionManager CreateRegionManager();

    /// <summary>关联视图类型；按 containerName 从 ScaffoldDiCollection 查找页面所在模块的容器。</summary>
    /// <param name="regionName">页面将加入的区域名称，不是模块名称或导航路由名称。</param>
    /// <param name="viewType">已在目标容器中注册的页面类型，不会使用反射创建未注册类型。</param>
    /// <param name="containerName">构建子容器时使用的 ContainerName；仅当它与 ModuleName 相同时才传模块名称。null 按 ServiceProvider(null) 获取父容器，模块页面应显式指定名称。</param>
    void RegisterViewWithRegion(string regionName, Type viewType, string? containerName = null);
    /// <summary>关联无参视图工厂；使用指定模块容器初始化 DataContext，区域不存在时延迟加载。</summary>
    /// <param name="regionName">页面将加入的区域名称；区域尚不存在时保存注册，待挂载时执行。</param>
    /// <param name="getView">返回非 null 页面实例的工厂；页面构造所需依赖由调用方负责。</param>
    /// <param name="containerName">用于调用页面 IScaffoldDataContext.SetDataContext 的子容器注册名；null 按 ServiceProvider(null) 获取父容器。</param>
    void RegisterViewWithRegion(string regionName, Func<object> getView, string? containerName = null);
    /// <summary>关联视图工厂；工厂和 DataContext 初始化均使用指定模块容器，区域不存在时延迟加载。</summary>
    /// <param name="regionName">页面将加入的区域名称，与宿主 RegionName 对应。</param>
    /// <param name="getView">接收指定容器并返回非 null 页面实例的工厂。</param>
    /// <param name="containerName">页面与 ViewModel 所属子容器的 ContainerName；null 获取父容器，指定名称不存在时不会回退。</param>
    void RegisterViewWithRegion(string regionName, Func<IServiceProvider, object> getView, string? containerName = null);

    /// <summary>向指定区域发起导航，返回是否找到区域，最终结果由回调提供。</summary>
    /// <param name="regionName">当前管理器中已创建的目标区域名称。</param>
    /// <param name="target">已在 NavigationRegistry 注册的导航路由 URI，可包含查询参数。</param>
    /// <param name="navigationCallback">接收最终导航结果的回调；通过 Error 区分失败和取消。</param>
    /// <param name="parameters">附加对象参数；追加在 URI 查询参数之后，保留同名多值。null 表示不附加。</param>
    /// <returns>找到区域返回 true，否则返回 false；不表示导航是否成功。</returns>
    bool RequestNavigate(string regionName, Uri target, Action<NavigationResult> navigationCallback, NavigationParameters? parameters = null);
    /// <summary>使用 URI 字符串发起导航，最终结果由回调提供。</summary>
    /// <param name="regionName">当前管理器中已创建的目标区域名称。</param>
    /// <param name="target">导航路由字符串，可为相对或绝对 URI，并可带查询参数。</param>
    /// <param name="navigationCallback">接收最终成功、取消或失败结果的回调。</param>
    /// <param name="parameters">追加到查询参数之后的对象参数；null 表示不附加。</param>
    /// <returns>是否找到目标区域，不表示导航完成状态。</returns>
    bool RequestNavigate(string regionName, string target, Action<NavigationResult> navigationCallback, NavigationParameters? parameters = null);

    /// <summary>将导航排入 UI 队列，异步等待确认及最终结果。页面构造和激活仍在 UI 线程执行。</summary>
    Task<NavigationResult> RequestNavigateAsync(string regionName, Uri target, NavigationParameters? parameters = null);
    /// <summary>使用路由字符串异步导航，可携带查询参数。</summary>
    Task<NavigationResult> RequestNavigateAsync(string regionName, string target, NavigationParameters? parameters = null);

    /// <summary>使用指定模块容器初始化视图的生成式 DataContext，并添加到已注册区域。</summary>
    /// <param name="regionName">页面将加入的已注册区域名称。</param>
    /// <param name="view">已创建的页面对象；实现 IScaffoldDataContext 时通过该接口初始化上下文。</param>
    /// <param name="containerName">初始化页面上下文使用的子容器 ContainerName；null 按 ServiceProvider(null) 获取父容器。</param>
    void AddToRegion(string regionName, object view, string? containerName = null);
}