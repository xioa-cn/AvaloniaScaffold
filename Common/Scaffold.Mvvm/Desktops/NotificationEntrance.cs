using Avalonia.Controls;
using System.Diagnostics;
using Avalonia.Media;

namespace Scaffold.Mvvm.Desktops;

internal static class NotificationEntrance {
    internal static void Prepare(Control card, double distance, double vertical = 0) {
        var slide = new TranslateTransform(distance, vertical);
        card.RenderTransform = slide;
        card.Opacity = 0;
        if (card.IsLoaded) Start(card, EventArgs.Empty); else card.Loaded += Start;

        void Start(object? sender, EventArgs args) {
            card.Loaded -= Start;
            if (TopLevel.GetTopLevel(card) is not { } window) {
                slide.X = 0;
                slide.Y = 0;
                card.Opacity = 1;
                return;
            }
            TimeSpan? start = null;
            void Frame(TimeSpan now) {
                if (TopLevel.GetTopLevel(card) != window || card.RenderTransform != slide) return;
                start ??= now;
                var progress = Math.Clamp((now - start.Value).TotalMilliseconds / 280, 0, 1);
                slide.X = distance * Math.Pow(1 - progress, 3);
                slide.Y = vertical * Math.Pow(1 - progress, 3);
                card.Opacity = Math.Min(1, progress * 3);
                if (progress < 1) window.RequestAnimationFrame(Frame);
            }
            window.RequestAnimationFrame(Frame);
        }
    }

    internal static async Task ExitAsync(Control card, Action<double>? setRemainingSpace = null, double? vertical = null) {
        var offset = (card.RenderTransform as TranslateTransform)?.X ?? 0;
        var offsetY = (card.RenderTransform as TranslateTransform)?.Y ?? 0;
        var slide = new TranslateTransform(offset, offsetY);
        card.RenderTransform = slide;
        card.IsHitTestVisible = false;
        var opacity = card.Opacity;
        var clock = Stopwatch.StartNew();
        while (TopLevel.GetTopLevel(card) is Window { IsVisible: true }) {
            var progress = Math.Min(1, clock.Elapsed.TotalMilliseconds / 200);
            slide.X = offset + ((vertical.HasValue ? 0 : card.Bounds.Width) - offset) * progress * progress;
            slide.Y = offsetY + ((vertical ?? 0) - offsetY) * progress * progress;
            card.Opacity = opacity * (1 - progress);
            setRemainingSpace?.Invoke(1 - progress * progress * (3 - 2 * progress));
            if (progress >= 1) break;
            await Task.Delay(16);
        }
    }
}
