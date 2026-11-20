using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Ursa.Controls.OverlayShared;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

public partial class AuthGradeDialog : UserControl {
    public AuthGradeDialog() => InitializeComponent();

    private void OnCancel(object? sender, RoutedEventArgs args) => Close();

    private void Close() => this.FindAncestorOfType<OverlayFeedbackElement>()?.Close();

    private async void OnSave(object? sender, RoutedEventArgs args) {
        if (DataContext is not AuthViewModel vm || vm.Busy) return;
        await vm.SaveCommand.ExecuteAsync(null);
        if (!vm.Editing) Close();
    }
}
