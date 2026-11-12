namespace Scaffold.Mvvm.Navigation;

public interface INavigateAsync {
    /// <summary>在 UI 线程发起导航，通过回调获取成功、取消或失败结果。</summary>
    void RequestNavigate(Uri target, Action<NavigationResult> navigationCallback, NavigationParameters? navigationParameters = null);
}