using Avalonia;
using Avalonia.Controls;

namespace Scaffold.Foundation.Views.Windows;

public sealed class MenuReveal : Decorator {
    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<MenuReveal, double>(nameof(Progress));

    static MenuReveal() => AffectsMeasure<MenuReveal>(ProgressProperty);

    public double Progress {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) {
        if (Progress <= 0 || Child is null) return default;
        Child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        return new Size(Child.DesiredSize.Width, Child.DesiredSize.Height * Progress);
    }

    protected override Size ArrangeOverride(Size finalSize) {
        if (Progress > 0 && Child is not null)
            Child.Arrange(new Rect(0, 0, finalSize.Width, Child.DesiredSize.Height));
        return finalSize;
    }
}
