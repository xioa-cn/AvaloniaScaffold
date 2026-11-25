using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Scaffold.Foundation.Views.Windows;

public partial class WindowCaptionButtons : UserControl {
    private WindowState _stateBeforeFullScreen = WindowState.Normal;

    public WindowCaptionButtons() => InitializeComponent();

    private void OnMinimizeClick(object? sender, RoutedEventArgs args) {
        if (TopLevel.GetTopLevel(this) is Window window) window.WindowState = WindowState.Minimized;
    }

    private void OnMaximizeClick(object? sender, RoutedEventArgs args) {
        if (TopLevel.GetTopLevel(this) is Window window) {
            window.WindowState =
                window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }
    }

    private void OnFullScreenClick(object? sender, RoutedEventArgs args) {
        if (TopLevel.GetTopLevel(this) is not Window window) return;
        if (window.WindowState == WindowState.FullScreen) {
            window.WindowState = _stateBeforeFullScreen;
        }
        else {
            _stateBeforeFullScreen = window.WindowState;
            window.WindowState = WindowState.FullScreen;
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs args) => (TopLevel.GetTopLevel(this) as Window)?.Close();
}
