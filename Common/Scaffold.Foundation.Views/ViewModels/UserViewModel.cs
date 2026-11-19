using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class UserViewModel : ViewModelBase {
    [ScaffoldConstructor(ServiceKeyed = nameof(UserViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    [InjectionConstructor]
    public partial UserViewModel();
}