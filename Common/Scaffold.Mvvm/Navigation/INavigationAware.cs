namespace Scaffold.Mvvm.Navigation;

public interface INavigationAware
{
    /// <summary>判断当前实例能否复用于目标导航。</summary>
    bool IsNavigationTarget(NavigationContext navigationContext);
    /// <summary>离开当前活动视图时调用。</summary>
    void OnNavigatedFrom(NavigationContext navigationContext);
    /// <summary>目标视图激活后调用。</summary>
    void OnNavigatedTo(NavigationContext navigationContext);
}