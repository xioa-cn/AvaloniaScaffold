using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

[Properties]
public partial class MainViewModel : ViewModelBase {
    [ScaffoldConstructor(ServiceLifetime = ServiceLifetime.Singleton)]
    public MainViewModel() {
    }
}