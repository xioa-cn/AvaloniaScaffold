using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

public partial class MainViewModel : ViewModelBase {
    [ScaffoldConstructor(ServiceLifetime = ServiceLifetime.Singleton)]
    public MainViewModel() {
    }
}