using Scaffold.Mvvm.Navigation;

namespace Scaffold.Mvvm.Region;

public interface IRegionManager
{
    IRegionCollection Regions { get; }
    IRegionManager CreateRegionManager();

    void RegisterViewWithRegion(string regionName, Type viewType);
    void RegisterViewWithRegion(string regionName, Func<object> getView);

    bool RequestNavigate(string regionName, Uri target, Action<NavigationResult> navigationCallback, NavigationParameters? parameters = null);
    bool RequestNavigate(string regionName, string target, Action<NavigationResult> navigationCallback, NavigationParameters? parameters = null);

    void AddToRegion(string regionName, object view);
}