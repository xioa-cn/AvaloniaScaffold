using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Scaffold.Exceptions.TrackingTags;

namespace Scaffold.Foundation.Views.ComTray;

public partial class LocalNativeMenu : NativeMenu {
    public LocalNativeMenu() => AvaloniaXamlLoader.Load(this);

    private void OnOpen(object? sender, EventArgs args) {
        TrackingTagsExtensions.RecordUserAction("Tray", "Tray.Open", (sender as NativeMenuItem)?.Header);
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } window }) return;
        if (!window.IsVisible) window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }

    private void OnExit(object? sender, EventArgs args) {
        TrackingTagsExtensions.RecordUserAction("Tray", "Tray.Exit", (sender as NativeMenuItem)?.Header);
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.TryShutdown();
    }
}