using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Scaffold.Foundation.Views.Windows;

public sealed class SeedColorPlane : Control {
    public static readonly StyledProperty<HsvColor> HsvColorProperty =
        AvaloniaProperty.Register<SeedColorPlane, HsvColor>(nameof(HsvColor));

    private static readonly LinearGradientBrush Shade = new() {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Colors.Transparent, 0), new GradientStop(Colors.Black, 1) }
    };
    private static readonly Pen OuterRing = new(Brushes.Black, 3);
    private static readonly Pen InnerRing = new(Brushes.White, 1.5);
    private readonly LinearGradientBrush _tint = new() {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Colors.White, 0), new GradientStop(Colors.Red, 1) }
    };

    static SeedColorPlane() => AffectsRender<SeedColorPlane>(HsvColorProperty);

    public HsvColor HsvColor {
        get => GetValue(HsvColorProperty);
        set => SetValue(HsvColorProperty, value);
    }

    public override void Render(DrawingContext context) {
        var area = new Rect(Bounds.Size);
        var color = HsvColor;
        _tint.GradientStops[1].Color = new HsvColor(1, color.H, 1, 1).ToRgb();
        context.FillRectangle(_tint, area);
        context.FillRectangle(Shade, area);
        var center = new Point(color.S * Math.Max(0, area.Width - 1), (1 - color.V) * Math.Max(0, area.Height - 1));
        using (context.PushClip(area)) {
            context.DrawEllipse(null, OuterRing, center, 7, 7);
            context.DrawEllipse(null, InnerRing, center, 7, 7);
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs args) {
        if (!args.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        args.Pointer.Capture(this);
        Pick(args.GetPosition(this));
        args.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs args) {
        if (args.Pointer.Captured == this) Pick(args.GetPosition(this));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs args) {
        if (args.Pointer.Captured != this) return;
        Pick(args.GetPosition(this));
        args.Pointer.Capture(null);
    }

    private void Pick(Point point) {
        if (Bounds.Width <= 1 || Bounds.Height <= 1) return;
        var saturation = Math.Clamp(point.X / (Bounds.Width - 1), 0, 1);
        var value = 1 - Math.Clamp(point.Y / (Bounds.Height - 1), 0, 1);
        SetCurrentValue(HsvColorProperty, new HsvColor(HsvColor.A, HsvColor.H, saturation, value));
    }
}
