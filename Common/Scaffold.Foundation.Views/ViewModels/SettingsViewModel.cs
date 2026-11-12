using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

public partial class SettingsViewModel : ViewModelBase {
    [ScaffoldConstructor(ServiceLifetime = ServiceLifetime.Singleton)]
    public SettingsViewModel([FromKeyedServices("Key1")] MainViewModel mainViewModel) {
    }
}