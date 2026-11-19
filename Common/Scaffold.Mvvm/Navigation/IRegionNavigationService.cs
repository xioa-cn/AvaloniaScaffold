using Scaffold.Mvvm.Region;

namespace Scaffold.Mvvm.Navigation;

public interface IRegionNavigationService : INavigateAsync {
    bool IsNavigating { get; }
    IRegion Region { get; set; }
    IRegionNavigationJournal Journal { get; }

    event EventHandler<RegionNavigationEventArgs> Navigating;
    event EventHandler<RegionNavigationEventArgs> Navigated;
    event EventHandler<RegionNavigationFailedEventArgs> NavigationFailed;
}