using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Scaffold.Foundation.Views.Windows;

public partial class DetachedTabWindow : Window {
    public DetachedTabWindow() {
        InitializeComponent();
        Dialogs.HostId = $"DetachedDialogs-{Guid.NewGuid():N}";
    }

    internal static string DialogHostFor(Control page) => TopLevel.GetTopLevel(page) is DetachedTabWindow window
        ? window.Dialogs.HostId!
        : "MainDialogs";

    private void OnFrameContentSizeChanged(object? sender, SizeChangedEventArgs args) {
        if (sender is Grid { Parent: Border frame } content) {
            var radius = Math.Max(0, frame.CornerRadius.TopLeft - frame.BorderThickness.Left);
            content.Clip = new RectangleGeometry { Rect = new Rect(args.NewSize), RadiusX = radius, RadiusY = radius };
        }
    }

    internal event EventHandler? ReturnRequested;
    internal DetachedTabWindow(Geometry? icon) : this() {
        if (icon != null) TitleIcon.Data = icon;
    }
    internal Control? Page { get => PageHost.Content as Control; set => PageHost.Content = value; }

    private void OnReturnClick(object? sender, RoutedEventArgs args) => ReturnRequested?.Invoke(this, EventArgs.Empty);
    private void ToggleMaximized() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnTitlePressed(object? sender, PointerPressedEventArgs args) {
        if (!args.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (args.ClickCount == 2) ToggleMaximized();
        else BeginMoveDrag(args);
    }
}
