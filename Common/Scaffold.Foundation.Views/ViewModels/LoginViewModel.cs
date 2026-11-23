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

    private bool _restoring;
    public bool CanRemember => OperatingSystem.IsWindows();
    [ObservableProperty] public partial bool RememberPassword { get; set; }
    [ObservableProperty] public partial bool AutoLogin { get; set; }

    partial void OnRememberPasswordChanged(bool value) {
        if (value || _restoring) return;
        AutoLogin = false;
        try { RememberedLogin.Clear(); } catch (Exception) { Error = LangSource.Instance.LoginOptions_StorageError; }
    }

    partial void OnAutoLoginChanged(bool value) {
        if (_restoring) return;
        if (value) RememberPassword = true;
        else if (RememberPassword) {
            try { if (RememberedLogin.Read() is { Automatic: true } saved) (saved with { Automatic = false }).Save(); }
            catch (Exception) { Error = LangSource.Instance.LoginOptions_StorageError; }
        }
    }

    internal void DisableAutomaticLogin() => AutoLogin = false;

    public void ConstructionInitialization() {
        Online.Shared.SignOut();
        _host.ConfigureLoginWindow();
        _restoring = true;
        try {
            if (RememberedLogin.Read() is { } saved) {
                Account = saved.Account;
                Password = saved.Password;
                RememberPassword = true;
                AutoLogin = saved.Automatic;
            }
        } catch (Exception) { Error = LangSource.Instance.LoginOptions_StorageError; }
        finally { _restoring = false; }
    }

    [RelayCommand]
    private void Close() => _host.CloseLoginWindow();

    [ObservableProperty] public partial string Account { get; set; } = "";
    [ObservableProperty] public partial string Password { get; set; } = "";
    [ObservableProperty] public partial string? Error { get; set; }
    [ObservableProperty] public partial bool Busy { get; set; }

    [ObservableProperty] public partial string NewAccount { get; set; } = "";
    [ObservableProperty] public partial string NewPassword { get; set; } = "";
    [ObservableProperty] public partial string ConfirmPassword { get; set; } = "";
    [ObservableProperty] public partial string? RegistrationMessage { get; set; }

    [RelayCommand]
    private async Task RegisterAsync() {
        if (Busy) return;
        var text = LangSource.Instance;
        if (string.IsNullOrWhiteSpace(NewAccount) || string.IsNullOrWhiteSpace(NewPassword)) { RegistrationMessage = text.Login_Required; return; }
        if (NewPassword != ConfirmPassword) { RegistrationMessage = text.Register_Mismatch; return; }
        Busy = true;
        try {
            if (!await _users.RegisterAsync(NewAccount, NewPassword)) { RegistrationMessage = text.Register_Unavailable; return; }
            Account = NewAccount.Trim();
            NewPassword = ConfirmPassword = Password = "";
            Error = null;
            RegistrationMessage = text.Register_Done;
        } catch (Exception) { RegistrationMessage = text.Register_Failed; }
        finally { Busy = false; }
    }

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
            if (await _users.SignInAsync(Account, Password)) {
                if (RememberPassword && CanRemember) {
                    try { new RememberedLogin(Account.Trim(), Password, AutoLogin).Save(); }
                    catch (Exception) { Online.Shared.SignOut(); Error = LangSource.Instance.LoginOptions_StorageError; return; }
                }
                _host.OpenWorkspace();
            } else {
                AutoLogin = false;
                Error = LangSource.Instance.Login_Invalid;
            }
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