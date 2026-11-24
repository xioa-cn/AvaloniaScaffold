using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Scaffold.Foundation.Views.Windows;

public sealed class MorphingTabIndicator : Control {
    public static readonly StyledProperty<double> StartProperty = AvaloniaProperty.Register<MorphingTabIndicator, double>("Start");
    public static readonly StyledProperty<double> SpanProperty = AvaloniaProperty.Register<MorphingTabIndicator, double>("Span");
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<MorphingTabIndicator, IBrush?>(nameof(Fill));
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    private (double Start, double Span)? _target;

    static MorphingTabIndicator() => AffectsRender<MorphingTabIndicator>(StartProperty, SpanProperty, FillProperty);

    internal void Follow(Border tab) {
        if (tab.Bounds.Width <= 0 || tab.TranslatePoint(default, this) is not { } point) return;
        var target = (point.X, tab.Bounds.Width);
        if (_target == target) return;
        SetValue(StartProperty, target.X);
        SetValue(SpanProperty, target.Width);
        if (_target == null) {
            var duration = TimeSpan.FromMilliseconds(210);
            Transitions = [new DoubleTransition { Property = StartProperty, Duration = duration, Easing = new CubicEaseOut() },
                new DoubleTransition { Property = SpanProperty, Duration = duration, Easing = new CubicEaseOut() }];
        }
        _target = target;
    }

    public override void Render(DrawingContext context) {
        var left = GetValue(StartProperty);
        var right = left + GetValue(SpanProperty);
        var bottom = Bounds.Height;
        if (right - left < 20 || bottom < 20) return;
        var shape = new StreamGeometry();
        using (var path = shape.Open()) {
            path.BeginFigure(new Point(left - 6, bottom), true);
            path.QuadraticBezierTo(new Point(left, bottom), new Point(left, bottom - 6));
            path.LineTo(new Point(left, 10));
            path.QuadraticBezierTo(new Point(left, 1), new Point(left + 9, 1));
            path.LineTo(new Point(right - 9, 1));
            path.QuadraticBezierTo(new Point(right, 1), new Point(right, 10));
            path.LineTo(new Point(right, bottom - 6));
            path.QuadraticBezierTo(new Point(right, bottom), new Point(right + 6, bottom));
            path.EndFigure(true);
        }
        context.DrawGeometry(Fill, null, shape);
    }
}
