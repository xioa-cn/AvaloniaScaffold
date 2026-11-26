using System.Diagnostics.CodeAnalysis;

namespace Scaffold.Mvvm.Navigation;

/// <summary>提供导航页面注册入口；区域导航请求仍通过 IRegionManager 或 IRegionNavigationService 发起。</summary>
public interface INavigationService {
    void RegisterViewModel<TService, TPage, TViewModel>(string target, string? containerName = null,
        string? serviceKey = null, string? viewModelKey = null)
        where TService : class where TPage : Avalonia.Controls.Control, TService where TViewModel : class, IPageViewModel<TPage>;

    void AddAccessRule(Func<string, bool> rule);
    /// <summary>以指定服务类型注册容器中已有的具体页面，不会向 DI 添加服务。</summary>
    /// <typeparam name="TService">DI 注册的服务类型。</typeparam>
    /// <typeparam name="TImplementation">实际页面类型，用于校验解析结果和页面复用。</typeparam>
    /// <param name="target">唯一导航路由名，不能包含查询参数或片段。</param>
    /// <param name="containerName">页面所属子容器名称；null 获取父容器。</param>
    /// <param name="serviceKey">容器内部的服务键；null 解析普通服务。</param>
    void Register<TService,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>(
        string target, string? containerName = null, string? serviceKey = null)
        where TService : class
        where TImplementation : class, TService;

    /// <summary>注册目标容器中已有的页面类型，页面和数据上下文使用同一个容器解析。</summary>
    /// <param name="target">唯一导航路由名，与导航 URI 去除查询参数和片段后的内容匹配，不能包含问号或井号。</param>
    /// <param name="viewType">实际页面类型，用于校验解析结果和查找可复用页面，不会反射创建未注册类型。</param>
    /// <param name="containerName">页面所属子容器的 ContainerName；null 按 ScaffoldDiCollection.ServiceProvider(null) 获取父容器，指定名称不存在时不回退。</param>
    /// <param name="serviceKey">目标容器内部的 keyed 服务键，不是容器名称；null 表示解析普通服务。</param>
    /// <param name="serviceType">DI 注册的服务类型，可为页面的父类或接口；null 使用 viewType。</param>
    void Register(string target, Type viewType, string? containerName = null, string? serviceKey = null,
        Type? serviceType = null);

    /// <summary>注册显式页面工厂，执行时按注册名称获取现有模块容器。</summary>
    /// <param name="target">唯一导航路由名，不能包含查询参数或片段。</param>
    /// <param name="factory">接收目标容器并返回非 null 页面实例的工厂；随后通过 IScaffoldDataContext 初始化页面上下文。</param>
    /// <param name="containerName">页面所属子容器的 ContainerName；null 获取父容器，指定名称不存在时不回退。</param>
    /// <param name="viewType">可选的页面类型提示，用于查找可复用页面；null 时仅按注册记录身份复用。</param>
    void Register(string target, Func<IServiceProvider, object> factory, string? containerName = null,
        Type? viewType = null);
}