using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Scaffold.Foundation.Views.ViewModels;
using Ursa.Controls.OverlayShared;

namespace Scaffold.Foundation.Views.Windows;

public partial class ProfileEditDialog : UserControl {
    public ProfileEditDialog() => InitializeComponent();
    private void Close() => this.FindAncestorOfType<OverlayFeedbackElement>()?.Close();
    private void OnCancel(object? sender, RoutedEventArgs args) => Close();
    private async void OnSave(object? sender, RoutedEventArgs args) {
        if (DataContext is ProfileViewModel vm && await vm.SaveAsync()) Close();
    }
}
