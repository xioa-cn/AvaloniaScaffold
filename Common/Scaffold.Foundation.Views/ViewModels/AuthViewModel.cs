using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class AuthViewModel : ViewModelBase {
    [ScaffoldConstructor(ServiceKeyed = nameof(AuthViewModel),ServiceLifetime = ServiceLifetime.Singleton)]
    public AuthViewModel() {
    }
}