using Scaffold.Mvvm.Navigation;

namespace Scaffold.Mvvm.Region;

public interface IRegion : INavigateAsync {
    string Name { get; set; }
    IViewsCollection Views { get; }
    IViewsCollection ActiveViews { get; }
    IRegionNavigationService NavigationService { get; set; }
    IRegionBehaviorCollection Behaviors { get; }

    void Add(object view);
    void Remove(object view);
    void Activate(object view);
    void Deactivate(object view);
    object GetView(string viewName);
}