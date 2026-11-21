using Microsoft.Extensions.DependencyInjection;
using Scaffold.Authorization.Utils;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class ProfileViewModel : ViewModelBase, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(ProfileViewModel), ServiceLifetime = ServiceLifetime.Transient)]
    public ProfileViewModel() { }

    public OnlineUser? User => Online.Shared.User;
    public bool IsNavigationTarget(NavigationContext navigationContext) => true;
    public void OnNavigatedTo(NavigationContext navigationContext) => OnPropertyChanged(nameof(User));
    public void OnNavigatedFrom(NavigationContext navigationContext) { }
}
