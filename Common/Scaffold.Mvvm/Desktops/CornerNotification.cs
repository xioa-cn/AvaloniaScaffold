using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Ursa.Controls;

namespace Scaffold.Mvvm.Desktops;

internal static class CornerNotification {
    private sealed class Tray(NotificationKind kind) : StackPanel {
        public NotificationKind Kind { get; } = kind;
    }

    internal static async Task<MessageBoxResult> ShowAsync(Window owner, NotificationKind kind, NotificationType type,
        Control content, TimeSpan duration, bool canClose, TaskCompletionSource<MessageBoxResult> completion) {
        var surface = owner.Presenter ?? (Visual)owner;
        var layer = AdornerLayer.GetAdornerLayer(surface) ?? throw new InvalidOperationException("当前窗口没有通知覆盖层。");
        var tray = layer.Children.OfType<Tray>().FirstOrDefault(item => item.Kind == kind);
        if (tray == null) {
            tray = new Tray(kind) { MaxWidth = 326, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(16),
                VerticalAlignment = kind == NotificationKind.TNotification ? VerticalAlignment.Top : VerticalAlignment.Bottom };
            AdornerLayer.SetAdornedElement(tray, surface);
            layer.Children.Add(tray);
        }

        var root = new Grid { Width = 314, Background = Brushes.Transparent };
        var panel = new DockPanel { Margin = new Thickness(32, 14, 14, 14) };
        if (canClose) {
            var close = new Button { Content = "×", Width = 24, Height = 24, MinWidth = 0, MinHeight = 0, Padding = default,
                Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Top };
            close.Bind(Button.ForegroundProperty, new DynamicResourceExtension("ScaffoldOnSurfaceVariantBrush"));
            close.Click += (_, _) => completion.TrySetResult(MessageBoxResult.None);
            DockPanel.SetDock(close, Dock.Right);
            panel.Children.Add(close);
        }
        panel.Children.Add(content);
        var fill = new ScaleTransform(1, 1);
        var line = new Border { Height = 2, Margin = new Thickness(12, 0), VerticalAlignment = VerticalAlignment.Top,
            RenderTransformOrigin = RelativePoint.TopLeft, RenderTransform = fill, IsVisible = duration > TimeSpan.Zero };
        line.Opacity = 0.65;
        line.Bind(Border.BackgroundProperty, new DynamicResourceExtension("ScaffoldOnSurfaceVariantBrush"));
        var card = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Margin = new Thickness(17, 0, 0, 0),
            BoxShadow = BoxShadows.Parse("0 2 6 0 #30000000"), Child = new Grid { Children = { panel, line } } };
        card.Bind(Border.BackgroundProperty, new DynamicResourceExtension("ScaffoldSurfaceContainerHighBrush"));
        card.Bind(Border.BorderBrushProperty, new DynamicResourceExtension("ScaffoldOutlineVariantBrush"));
        var icon = new PathIcon { Width = 34, Height = 34 };
        icon.Bind(PathIcon.DataProperty, new DynamicResourceExtension($"NotificationCard{type}IconPathData"));
        icon.Bind(PathIcon.ForegroundProperty, new DynamicResourceExtension($"NotificationCard{type}IconForeground"));
        root.Children.Add(card);
        root.Children.Add(new Border { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            CornerRadius = new CornerRadius(17), Background = Brushes.White, Child = icon });
        NotificationEntrance.Prepare(root, root.Width + tray.Margin.Right);
        var slot = new Border { Child = root, Padding = kind == NotificationKind.TNotification ? new Thickness(0,0,0,12) : new Thickness(0,12,0,0) };
        if (kind == NotificationKind.TNotification) tray.Children.Add(slot); else tray.Children.Insert(0, slot);
        var clock = new Stopwatch();
        void Refresh() {
            fill.ScaleX = Math.Clamp(1 - clock.Elapsed / duration, 0, 1);
            if (clock.Elapsed >= duration) completion.TrySetResult(MessageBoxResult.None);
        }
        if (duration > TimeSpan.Zero) {
            root.PointerEntered += (_, _) => { clock.Stop(); Refresh(); };
            root.PointerExited += (_, _) => clock.Start();
            if (!root.IsPointerOver) clock.Start();
        }
        void Dismiss(object? sender, EventArgs args) => completion.TrySetResult(MessageBoxResult.None);
        owner.Closed += Dismiss;
        try {
            while (duration > TimeSpan.Zero && !completion.Task.IsCompleted) {
                await Task.Delay(32);
                if (clock.IsRunning) Refresh();
            }
            var result = await completion.Task;
            var height = slot.Bounds.Height;
            var padding = slot.Padding;
            root.Height = root.Bounds.Height;
            root.VerticalAlignment = kind == NotificationKind.TNotification ? VerticalAlignment.Top : VerticalAlignment.Bottom;
            await NotificationEntrance.ExitAsync(root, remaining => {
                slot.Height = height * remaining;
                slot.Padding = padding * remaining;
            });
            return result;
        }
        finally {
            owner.Closed -= Dismiss;
            tray.Children.Remove(slot);
            clock.Stop();
            if (tray.Children.Count == 0) { layer.Children.Remove(tray); AdornerLayer.SetAdornedElement(tray, null); }
        }
    }
}
