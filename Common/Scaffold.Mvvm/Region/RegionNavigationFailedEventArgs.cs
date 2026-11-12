using Scaffold.Mvvm.Navigation;

namespace Scaffold.Mvvm.Region;

public class RegionNavigationFailedEventArgs {
    public NavigationContext NavigationContext { get; }
    public Exception Error { get; }
    public NavigationResult Result { get; }
    public RegionNavigationFailedEventArgs(NavigationContext context, Exception ex, NavigationResult result)
    {
        NavigationContext = context;
        Error = ex;
        Result = result;
    }
}