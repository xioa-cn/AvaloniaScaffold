using Microsoft.Extensions.DependencyInjection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Scaffold.Authorization.AuthorizationMapper.Services;
using Scaffold.Authorization.Utils;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class ProfileViewModel : ViewModelBase, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(ProfileViewModel), ServiceLifetime = ServiceLifetime.Transient)]
    public ProfileViewModel(AuthorizationUserService users) => _users = users;
    private readonly AuthorizationUserService _users;
    [ObservableProperty] public partial string DisplayName { get; set; } = "";
    [ObservableProperty] public partial bool EditingPassword { get; set; }
    public string AvatarName => UserAvatar.Name(User);
    public string AvatarInitial => UserAvatar.Initial(User);
    [ObservableProperty] public partial string CurrentPassword { get; set; } = "";
    [ObservableProperty] public partial string NewPassword { get; set; } = "";
    [ObservableProperty] public partial string Confirmation { get; set; } = "";
    [ObservableProperty] public partial string Message { get; set; } = "";
    [ObservableProperty] public partial bool Busy { get; set; }

    public OnlineUser? User => Online.Shared.User;
    public bool IsNavigationTarget(NavigationContext navigationContext) => true;
    public void OnNavigatedTo(NavigationContext navigationContext) {
        RefreshProfile();
    }
    private void RefreshProfile() {
        OnPropertyChanged(nameof(User));
        OnPropertyChanged(nameof(AvatarName));
        OnPropertyChanged(nameof(AvatarInitial));
    }
    public void BeginEdit(bool password) {
        EndEdit();
        EditingPassword = password;
        DisplayName = User?.Name ?? "";
    }
    public void EndEdit() { ClearPasswords(); DisplayName = Message = ""; }
    public void OnNavigatedFrom(NavigationContext navigationContext) => EndEdit();
    private void ClearPasswords() => CurrentPassword = NewPassword = Confirmation = "";

    public async Task<bool> SaveAsync() {
        var lang = LangSource.Instance;
        if (Busy) return false;
        if (EditingPassword && NewPassword != Confirmation) { Message = lang.Profile_Mismatch; return false; }
        Busy = true;
        try {
            var result = await _users.UpdateProfileAsync(EditingPassword ? null : DisplayName, CurrentPassword, EditingPassword ? NewPassword : null);
            Message = result switch {
                ProfileSaveResult.Saved => lang.Profile_Saved,
                ProfileSaveResult.Invalid => EditingPassword ? lang.ProfileEdit_InvalidPassword : lang.ProfileEdit_InvalidName,
                ProfileSaveResult.CredentialMismatch => lang.Profile_WrongPassword,
                ProfileSaveResult.AccountUnavailable => lang.Profile_Unavailable,
                _ => lang.Login_Required
            };
            if (result == ProfileSaveResult.Saved) {
                RefreshProfile();
            }
            return result == ProfileSaveResult.Saved;
        } catch (Exception) { Message = lang.UserPage_OperationError; return false; }
        finally { Busy = false; }
    }
}
