using Avalonia.Controls;
using Avalonia.Interactivity;
using Ursa.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<ProfileViewModel>(nameof(ProfileViewModel))]
public partial class ProfilePage : UserControl {
    [ScaffoldConstructor(ServiceType = typeof(Control), ServiceKeyed = nameof(ProfilePage), ServiceLifetime = ServiceLifetime.Transient)]
    public ProfilePage() => InitializeComponent();
    private bool _dialogOpen;
    private async void OnEditName(object? sender, RoutedEventArgs args) => await OpenEditorAsync(false);
    private async void OnEditPassword(object? sender, RoutedEventArgs args) => await OpenEditorAsync(true);

    private async Task OpenEditorAsync(bool password) {
        if (_dialogOpen || DataContext is not ProfileViewModel { User: not null } vm) return;
        _dialogOpen = true;
        try {
            vm.BeginEdit(password);
            await OverlayDialog.ShowCustomAsync<ProfileEditDialog, ProfileViewModel, object>(vm, DetachedTabWindow.DialogHostFor(this),
                new OverlayDialogOptions { CanLightDismiss = false, IsCloseButtonVisible = false });
        } finally { vm.EndEdit(); _dialogOpen = false; }
    }
}
