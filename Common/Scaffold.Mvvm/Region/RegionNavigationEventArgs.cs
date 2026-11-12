using Scaffold.Mvvm.Navigation;

namespace Scaffold.Mvvm.Region;

public class RegionNavigationEventArgs : EventArgs
{
    public NavigationContext NavigationContext { get; }
    public RegionNavigationEventArgs(NavigationContext context) => NavigationContext = context;
}