using Avalonia.Styling;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Scaffold.Configuration.Settings;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Region;
using Scaffold.Resources.Themes;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
[PropertiesSource]
public partial class MainViewModel : ViewModelBase, IAutomaticGeneration {

    public string Name { get; set; }
    
    [FromConstructorField] private readonly IRegionManager _regionManager;
    [FromConstructorField] private readonly IOptions<StartupSetting> _startupSetting;

    public double WindowWidth => _startupSetting.Value.WindowWidth;
    public double WindowHeight => _startupSetting.Value.WindowHeight;
    
    [Inject]
    [FromContainer(ScaffoldFoundationViewsCfg.Module)]
    private readonly ILogger<MainViewModel> _logger;
    
   

    [InjectionConstructor]
    [ScaffoldConstructor(ServiceLifetime = ServiceLifetime.Singleton, ServiceKeyed = "Main")]
    public partial MainViewModel(IRegionManager regionManager,IOptions<StartupSetting> startupSetting);

    public void ConstructionInitialization() {
        _logger.LogInformation("MainViewModel LogInformation");
        _logger.LogWarning("MainViewModel LogWarning");
        _logger.LogDebug("MainViewModel LogDebug");
        _logger.LogTrace("MainViewModel LogTrace");
        _logger.LogError("MainViewModel LogError");
        ThemeManager.SetMode(ThemeVariant.Light);
    }
}