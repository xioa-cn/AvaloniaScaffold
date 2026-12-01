using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Ursa.Controls;
using Scaffold.Authorization.AuthorizationMapper.Services;
using Avalonia.Markup.Xaml;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<UserViewModel>(nameof(UserViewModel))]
public partial class UserPage : UserControl {
    [ScaffoldConstructor(ServiceKeyed = nameof(UserPage), ServiceType = typeof(Control))]
    public UserPage() {
        InitializeComponent();
    }

    private async void OnCreate(object? sender, RoutedEventArgs args) => await OpenDialogAsync(null);

    private async Task OpenDialogAsync(UserSummary? row, bool delete = false) {
        if (DataContext is not UserViewModel { Busy: false, Browsing: true } vm) return;
        if (row == null) vm.CreateCommand.Execute(null);
        else if (delete) vm.RequestDeleteCommand.Execute(row);
        else vm.EditCommand.Execute(row);
        try {
            await OverlayDialog.ShowCustomAsync<UserManagementDialog, UserViewModel, object>(vm, DetachedTabWindow.DialogHostFor(this),
                new OverlayDialogOptions { CanLightDismiss = false, IsCloseButtonVisible = false });
        } finally {
            if (!vm.Browsing) vm.CancelCommand.Execute(null);
        }
    }

    private void OnRowActions(object? sender, RoutedEventArgs args) {
        if (sender is not Button { DataContext: UserSummary row } button || DataContext is not UserViewModel vm) return;
        var menu = new MenuFlyout();
        var edit = new MenuItem { Header = LangSource.Instance.UserPage_Edit };
        edit.Click += async (_, _) => await OpenDialogAsync(row);
        menu.Items.Add(edit);
        var delete = new MenuItem { Header = LangSource.Instance.UserPage_Delete };
        delete.Click += async (_, _) => await OpenDialogAsync(row, true);
        menu.Items.Add(delete);
        menu.ShowAt(button);
    }
}