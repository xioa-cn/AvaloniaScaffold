using Avalonia.Styling;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Region;
using Scaffold.Resources.Themes;

namespace Scaffold.Foundation.Views.ViewModels;

[Properties]
public partial class MainViewModel : ViewModelBase {
    private readonly IRegionManager _regionManager;

    [ScaffoldConstructor(ServiceLifetime = ServiceLifetime.Singleton, ServiceKeyed = "Main")]
    public MainViewModel(IRegionManager regionManager, ILogger<MainViewModel> logger) {
        _regionManager = regionManager;
        logger.LogInformation("MainViewModel LogInformation");
        logger.LogWarning("MainViewModel LogWarning");
        logger.LogDebug("MainViewModel LogDebug");
        logger.LogTrace("MainViewModel LogTrace");
        logger.LogError("MainViewModel LogError");
        ThemeManager.SetMode(ThemeVariant.Light);
        _regionManager.RequestNavigate("MainContent", CommonGenRoute.MainPage,
            callback => { Console.WriteLine(); });
    }
}