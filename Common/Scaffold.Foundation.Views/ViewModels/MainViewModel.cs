using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Region;

namespace Scaffold.Foundation.Views.ViewModels;

[Properties]
public partial class MainViewModel : ViewModelBase {
    private readonly IRegionManager _regionManager;

    [ScaffoldConstructor(ServiceLifetime = ServiceLifetime.Singleton, ServiceKeyed = "Main")]
    public MainViewModel(IRegionManager regionManager) {
        _regionManager = regionManager;

        _regionManager.RequestNavigate("MainContent", CommonGenRoute.Themes,
            callback => {
                Console.WriteLine();
            });
    }
}