using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class RouteViewModel : ViewModelBase {
    [InjectionConstructor]
    [ScaffoldConstructor(ServiceKeyed = nameof(RouteViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public partial RouteViewModel();
}