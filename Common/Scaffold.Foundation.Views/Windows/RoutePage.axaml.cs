using Avalonia.Controls;
using Avalonia.Interactivity;
using Ursa.Controls;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<RouteViewModel>(nameof(RouteViewModel))]
public partial class RoutePage : UserControl {
    [ScaffoldConstructor(ServiceKeyed = nameof(RoutePage), ServiceType = typeof(Control))]
    public RoutePage() {
        InitializeComponent();
    }

    private async void OnConfigureAccess(object? sender, RoutedEventArgs args) {
        if (DataContext is not RouteViewModel { Ready: true, Selected: { IsPage: true } page }) return;
        var editor = new RouteAccessSelection(page);
        await OverlayDialog.ShowCustomAsync<RouteAccessDialog, RouteAccessSelection, object>(editor, DetachedTabWindow.DialogHostFor(this),
            new OverlayDialogOptions { CanLightDismiss = false });
        if (editor.Accepted) page.ApplyAccess(editor.Restricted, editor.Grades);
    }
}