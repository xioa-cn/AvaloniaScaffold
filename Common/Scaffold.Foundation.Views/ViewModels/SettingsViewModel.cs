using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
[PropertiesSource]
public partial class SettingsViewModel : ViewModelBase {
    public string Name { get; set; }
    [ExcludedPropertySource] public string Age { get; set; }

    [ScaffoldConstructor(ServiceLifetime = ServiceLifetime.Singleton, ServiceKeyed = nameof(SettingsViewModel))]
    public SettingsViewModel([FromKeyedServices("Key1")] MainViewModel mainViewModel) {
    }
}