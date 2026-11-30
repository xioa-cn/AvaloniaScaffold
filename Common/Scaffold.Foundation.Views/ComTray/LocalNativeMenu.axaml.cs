using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Scaffold.Foundation.Views.ComTray;

public partial class LocalNativeMenu : NativeMenu {
    public LocalNativeMenu() => AvaloniaXamlLoader.Load(this);

    private void OnOpen(object? sender, EventArgs args) {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } window }) return;
        if (!window.IsVisible) window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }

    private void OnExit(object? sender, EventArgs args) =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.TryShutdown();
}