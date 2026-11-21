using Microsoft.Extensions.DependencyInjection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Scaffold.Authorization.AuthorizationMapper.Services;
using Scaffold.Authorization.Utils;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.Foundation.Views.Windows;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class LoginViewModel : ViewModelBase, IAutomaticGeneration {
    [FromConstructorField] private readonly AuthorizationUserService _users;
    [FromConstructorField] private readonly LoginWorkspaceHost _host;

    [InjectionConstructor]
    [ScaffoldConstructor(ServiceKeyed = nameof(LoginViewModel), ServiceLifetime = ServiceLifetime.Transient)]
    public partial LoginViewModel(AuthorizationUserService users, LoginWorkspaceHost host);

    public void ConstructionInitialization() {
        Online.Shared.SignOut();
        _host.ConfigureLoginWindow();
    }

    [RelayCommand]
    private void Close() => _host.CloseLoginWindow();

    [ObservableProperty] public partial string Account { get; set; } = "";
    [ObservableProperty] public partial string Password { get; set; } = "";
    [ObservableProperty] public partial string? Error { get; set; }
    [ObservableProperty] public partial bool Busy { get; set; }

    [RelayCommand]
    private async Task SignInAsync() {
        if (Busy) return;
        if (string.IsNullOrWhiteSpace(Account) || string.IsNullOrWhiteSpace(Password)) {
            Error = LangSource.Instance.Login_Required;
            return;
        }

        Busy = true;
        Error = null;
        try {
            if (await _users.SignInAsync(Account, Password)) _host.OpenWorkspace();
            else Error = LangSource.Instance.Login_Invalid;
        }
        catch (Exception) {
            Online.Shared.SignOut();
            Error = LangSource.Instance.Login_Failed;
        }
        finally {
            Password = "";
            Busy = false;
        }
    }
}