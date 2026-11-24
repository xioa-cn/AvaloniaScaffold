using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Controls.Notifications;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Ursa.Controls;

namespace Scaffold.Mvvm.Desktops;

internal sealed class DesktopToast : Window {
    private static readonly List<DesktopToast> OpenToasts = [];

    internal static async Task<MessageBoxResult> PresentAsync(Window source, Control content, NotificationType type,
        TaskCompletionSource<MessageBoxResult> result, TimeSpan duration, bool canClose) {
        var screen = source.Screens.ScreenFromWindow(source) ?? source.Screens.Primary
            ?? throw new InvalidOperationException("未找到用于显示通知的屏幕。");
        var toast = new DesktopToast {
            Width = Math.Min(300, screen.WorkingArea.Width / screen.Scaling), SizeToContent = SizeToContent.Height, MaxHeight = screen.WorkingArea.Height / screen.Scaling,
            Background = Brushes.Transparent, TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
            WindowDecorations = WindowDecorations.None, CanResize = false, Topmost = true, ShowInTaskbar = false,
            ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, RequestedThemeVariant = source.ActualThemeVariant,
            Title = source.Title
        };
        var panel = new DockPanel();
        if (canClose) {
            var close = new Button { Content = "×", Width = 24, Height = 24, MinWidth = 0, MinHeight = 0,
                Margin = new Thickness(4, 0, 0, 0), Padding = default, Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Top };
            close.Bind(Button.ForegroundProperty, new DynamicResourceExtension("ScaffoldOnSurfaceVariantBrush"));
            close.Click += (_, _) => result.TrySetResult(MessageBoxResult.None);
            DockPanel.SetDock(close, Dock.Right);
            panel.Children.Add(close);
        }
        panel.Children.Add(content);
        var body = new Grid { Children = { new ScrollViewer { Margin = new Thickness(10, 9), Content = panel } } };
        var card = new Border { CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(3, 0, 0, 0), Child = body };
        card.Bind(Border.BackgroundProperty, new DynamicResourceExtension("ScaffoldSurfaceContainerLowBrush"));
        card.Bind(Border.BorderBrushProperty, new DynamicResourceExtension($"NotificationCard{type}IconForeground"));
        NotificationEntrance.Prepare(card, toast.Width);
        toast.Content = card;
        void ThemeChanged(object? sender, EventArgs args) => toast.RequestedThemeVariant = source.ActualThemeVariant;
        void SourceClosed(object? sender, EventArgs args) => toast.Close();
        var area = screen.WorkingArea;
        toast._area = area;
        toast._scale = screen.Scaling;
        var clock = new Stopwatch();
        var fill = new ScaleTransform(1, 1);
        if (duration > TimeSpan.Zero) {
            var line = new Border { Height = 2, Margin = new Thickness(5, 0), VerticalAlignment = VerticalAlignment.Top,
                RenderTransformOrigin = RelativePoint.TopLeft, RenderTransform = fill, IsHitTestVisible = false };
            line.Opacity = 0.65;
            line.Bind(Border.BackgroundProperty, new DynamicResourceExtension("ScaffoldOnSurfaceVariantBrush"));
            body.Children.Add(line);
            card.PointerEntered += (_, _) => clock.Stop();
            card.PointerExited += (_, _) => clock.Start();
        }
        toast.Closed += (_, _) => {
            clock.Stop();
            source.ActualThemeVariantChanged -= ThemeChanged;
            source.Closed -= SourceClosed;
            OpenToasts.Remove(toast);
            ArrangeToasts(area);
            result.TrySetResult(MessageBoxResult.None);
        };
        toast.SizeChanged += (_, _) => ArrangeToasts(area);
        source.ActualThemeVariantChanged += ThemeChanged;
        source.Closed += SourceClosed;
        OpenToasts.Add(toast);
        ArrangeToasts(area);
        toast.Show();
        if (duration > TimeSpan.Zero) {
            if (!card.IsPointerOver) clock.Start();
            while (!result.Task.IsCompleted) {
                await Task.Delay(32);
                if (result.Task.IsCompleted || !clock.IsRunning) continue;
                fill.ScaleX = Math.Clamp(1 - clock.Elapsed / duration, 0, 1);
                if (clock.Elapsed >= duration) result.TrySetResult(MessageBoxResult.None);
            }
        }
        var answer = await result.Task;
        if (toast.IsVisible) {
            await NotificationEntrance.ExitAsync(card, remaining => { toast._remaining = remaining; ArrangeToasts(area); });
            if (toast.IsVisible) toast.Close();
        }
        return answer;
    }

    private PixelRect _area;
    private double _scale;
    private double _remaining = 1;
    private static void ArrangeToasts(PixelRect area) {
        var top = area.Y;
        foreach (var toast in OpenToasts.Where(toast => toast._area == area)) {
            var gap = (int)Math.Ceiling(8 * toast._scale);
            var position = new PixelPoint(area.Right - gap - (int)Math.Ceiling(toast.Width * toast._scale), top + gap);
            if (toast.Position != position) toast.Position = position;
            top += (int)Math.Round((toast.Bounds.Height * toast._scale + gap) * toast._remaining);
        }
    }
}
