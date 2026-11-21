using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Scaffold.Foundation.Views.ViewModels;
using Ursa.Controls.OverlayShared;

namespace Scaffold.Foundation.Views.Windows;

public partial class UserManagementDialog : UserControl {
    public UserManagementDialog() => InitializeComponent();

    private void Close() => this.FindAncestorOfType<OverlayFeedbackElement>()?.Close();
    private void OnCancel(object? sender, RoutedEventArgs args) => Close();

    private async void OnConfirm(object? sender, RoutedEventArgs args) {
        if (DataContext is not UserViewModel { Busy: false } vm) return;
        if (vm.Editing) await vm.SaveCommand.ExecuteAsync(null);
        else if (vm.Deleting) await vm.DeleteCommand.ExecuteAsync(null);
        if (vm.Browsing) Close();
    }
}
