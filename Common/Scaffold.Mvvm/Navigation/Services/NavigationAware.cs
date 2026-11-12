using Scaffold.Mvvm.Region;

namespace Scaffold.Mvvm.Navigation.Services;

/// <summary>可选的导航生命周期基类，默认允许离开、复用目标并保留视图。</summary>
public class NavigationAware : IConfirmNavigationRequest, IRegionMemberLifetime {
    public virtual bool KeepAlive => true;

    /// <summary>判断已有视图是否可用于本次导航，默认允许复用。</summary>
    public virtual bool IsNavigationTarget(NavigationContext navigationContext) => true;

    /// <summary>离开当前视图前的扩展点。</summary>
    public virtual void OnNavigatedFrom(NavigationContext navigationContext) { }

    /// <summary>目标视图激活后的扩展点。</summary>
    public virtual void OnNavigatedTo(NavigationContext navigationContext) { }

    /// <summary>默认允许导航；派生类可异步调用回调以等待用户确认。</summary>
    public virtual void ConfirmNavigationRequest(NavigationContext navigationContext, Action<bool> continuationCallback) {
        ArgumentNullException.ThrowIfNull(continuationCallback);
        continuationCallback(true);
    }
}
