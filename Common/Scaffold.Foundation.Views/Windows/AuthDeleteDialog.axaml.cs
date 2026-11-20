using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Scaffold.Foundation.Views.ViewModels;
using Ursa.Controls.OverlayShared;

namespace Scaffold.Foundation.Views.Windows;

public partial class AuthDeleteDialog : UserControl {
    public AuthDeleteDialog() => InitializeComponent();

    private void Close() => this.FindAncestorOfType<OverlayFeedbackElement>()?.Close();

    private void OnCancel(object? sender, RoutedEventArgs args) => Close();

    private async void OnConfirm(object? sender, RoutedEventArgs args) {
        if (DataContext is not AuthViewModel { Busy: false, Deleting: true } vm) return;
        await vm.DeleteCommand.ExecuteAsync(null);
        if (!vm.Deleting) Close();
    }
}
