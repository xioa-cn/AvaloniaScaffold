using Avalonia.Controls;
using Avalonia.Interactivity;
using Ursa.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<BtnAuthViewModel>(nameof(BtnAuthViewModel))]
public partial class BtnAuthPage : UserControl {
    [ScaffoldConstructor(ServiceKeyed = nameof(BtnAuthPage), ServiceType = typeof(Control), ServiceLifetime = ServiceLifetime.Transient)]
    public BtnAuthPage() => InitializeComponent();

    private async void OnConfigureAccess(object? sender, RoutedEventArgs args) {
        if (DataContext is not BtnAuthViewModel { Ready: true, Saving: false, Page: { } page, ControlName: { } name } vm) return;
        var editor = new RouteAccessSelection(LangSource.Instance.ButtonAccess_Dialog, $"{page} / {name}", vm.Restricted, vm.Grades);
        await OverlayDialog.ShowCustomAsync<RouteAccessDialog, RouteAccessSelection, object>(editor, DetachedTabWindow.DialogHostFor(this),
            new OverlayDialogOptions { CanLightDismiss = false });
        if (editor.Accepted && DataContext == vm && vm.Ready && vm.Page == page && vm.ControlName == name)
            vm.ApplyAccess(editor.Restricted, editor.Grades);
    }
}
