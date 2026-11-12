namespace Scaffold.Mvvm.Navigation;

public interface IConfirmNavigationRequest : INavigationAware
{
    /// <summary>确认是否允许离开；异步确认完成后调用回调，true 继续、false 取消。</summary>
    void ConfirmNavigationRequest(NavigationContext navigationContext, Action<bool> continuationCallback);
}