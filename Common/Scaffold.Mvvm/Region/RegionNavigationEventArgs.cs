using Scaffold.Mvvm.Navigation;

namespace Scaffold.Mvvm.Region;

public class RegionNavigationEventArgs : EventArgs
{
    public NavigationContext NavigationContext { get; }
    /// <summary>创建携带本次导航上下文的事件参数。</summary>
    public RegionNavigationEventArgs(NavigationContext context) => NavigationContext = context;
}