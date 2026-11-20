using Avalonia.Interactivity;
using Ursa.Controls;
using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<AuthViewModel>("AuthViewModel")]
public partial class AuthPage : UserControl {
    [ScaffoldConstructor(ServiceKeyed = nameof(AuthPage), ServiceType = typeof(Control),
        ServiceLifetime = ServiceLifetime.Transient)]
    public AuthPage() {
        InitializeComponent();
        Loaded += (_, _) => {
            if (DataContext is AuthViewModel vm) vm.RefreshCommand.Execute(null);
        };
    }

    private async void OnCreate(object? sender, RoutedEventArgs args) => await OpenEditorAsync(null);

    private async Task OpenEditorAsync(AuthorizationGrade? row) {
        if (DataContext is not AuthViewModel vm || vm.Busy || vm.Editing || vm.Deleting) return;
        if (row is null) vm.CreateCommand.Execute(null);
        else vm.EditCommand.Execute(row);
        try {
            await OverlayDialog.ShowCustomAsync<AuthGradeDialog, AuthViewModel, object>(vm, "MainDialogs",
                new OverlayDialogOptions { CanLightDismiss = false });
        } finally {
            if (vm.Editing) vm.CancelCommand.Execute(null);
        }
    }

    private void OnRowActions(object? sender, RoutedEventArgs args) {
        if (sender is not Button { DataContext: AuthorizationGrade row } button ||
            DataContext is not AuthViewModel vm) return;
        var menu = new MenuFlyout();
        var edit = new MenuItem { Header = LangSource.Instance.AuthPage_Edit };
        edit.Click += async (_, _) => await OpenEditorAsync(row);
        menu.Items.Add(edit);
        var delete = new MenuItem { Header = LangSource.Instance.AuthPage_Delete };
        delete.Click += async (_, _) => {
            if (vm.Busy || vm.Editing || vm.Deleting) return;
            vm.RequestDeleteCommand.Execute(row);
            try {
                await OverlayDialog.ShowCustomAsync<AuthDeleteDialog, AuthViewModel, object>(vm, "MainDialogs",
                    new OverlayDialogOptions { CanLightDismiss = false, ShowCloseButton = false });
            } finally {
                if (vm.Deleting) vm.CancelCommand.Execute(null);
            }
        };
        menu.Items.Add(delete);
        menu.ShowAt(button);
    }
}
