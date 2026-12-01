using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Scaffold.Authorization.Utils;
using Scaffold.Foundation.Views.Models;
using Ursa.Controls;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<SettingsAuthViewModel>(nameof(SettingsAuthViewModel))]
public partial class SettingsAuthPage : UserControl {
    internal bool IsMovingBetweenWindows { get; set; }
    [ScaffoldConstructor(ServiceType = typeof(Control), ServiceKeyed = nameof(SettingsAuthPage),
        ServiceLifetime = ServiceLifetime.Transient)]
    public SettingsAuthPage() {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => { Online.Shared.UserChanged += Refresh; if (!IsMovingBetweenWindows) Refresh(); };
        DetachedFromVisualTree += (_, _) => { Online.Shared.UserChanged -= Refresh; if (!IsMovingBetweenWindows) (DataContext as SettingsAuthViewModel)?.Clear(); };
    }

    private void Refresh() {
        if (!Dispatcher.UIThread.CheckAccess()) { Dispatcher.UIThread.Post(Refresh); return; }
        IsVisible = Online.Shared.IsSuperuser;
        if (DataContext is SettingsAuthViewModel vm) _ = vm.LoadAsync();
    }

    private async void Configure(object? sender, RoutedEventArgs args) {
        if (!Online.Shared.IsSuperuser || DataContext is not SettingsAuthViewModel { Selected: { } row } vm) return;
        var editor = new RouteAccessSelection(LangSource.Instance.ButtonAccess_SettingsDialog, row.FixedCaption!.Text, row.Restricted, row.Grades);
        await OverlayDialog.ShowCustomAsync<RouteAccessDialog, RouteAccessSelection, object>(editor, DetachedTabWindow.DialogHostFor(this), new OverlayDialogOptions { CanLightDismiss = false });
        if (editor.Accepted) vm.Apply(row, editor.Restricted, editor.Grades);
    }
}
