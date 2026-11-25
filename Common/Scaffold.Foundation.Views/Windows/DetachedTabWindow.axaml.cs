using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Scaffold.Foundation.Views.Windows;

public partial class DetachedTabWindow : Window {
    public DetachedTabWindow() => InitializeComponent();

    internal event EventHandler? ReturnRequested;
    internal Control? Page { get => PageHost.Content as Control; set => PageHost.Content = value; }

    private void OnReturnClick(object? sender, RoutedEventArgs args) => ReturnRequested?.Invoke(this, EventArgs.Empty);
    private void ToggleMaximized() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnTitlePressed(object? sender, PointerPressedEventArgs args) {
        if (!args.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (args.ClickCount == 2) ToggleMaximized();
        else BeginMoveDrag(args);
    }
}
