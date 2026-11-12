using Scaffold.Mvvm.Navigation;

namespace Scaffold.Mvvm.Region;

public interface IRegion : INavigateAsync {
    string Name { get; set; }
    IViewsCollection Views { get; }
    IViewsCollection ActiveViews { get; }
    IRegionNavigationService NavigationService { get; set; }
    IRegionBehaviorCollection Behaviors { get; }

    /// <summary>将视图添加到区域，不自动激活。</summary>
    void Add(object view);
    /// <summary>移除视图和活动状态，不释放容器拥有的实例。</summary>
    void Remove(object view);
    /// <summary>激活区域内的视图。</summary>
    void Activate(object view);
    /// <summary>取消视图活动状态，并应用 KeepAlive 生命周期规则。</summary>
    void Deactivate(object view);
    /// <summary>按注册名称获取视图，不存在时抛出 KeyNotFoundException。</summary>
    object GetView(string viewName);
}