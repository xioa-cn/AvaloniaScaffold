using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Scaffold.Foundation.Views.Windows;

public sealed class ShimmerNameText : TextBlock {
    public static readonly StyledProperty<double> SweepProperty =
        AvaloniaProperty.Register<ShimmerNameText, double>(nameof(Sweep), -0.5);

    public double Sweep {
        get => GetValue(SweepProperty);
        set => SetValue(SweepProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if ((change.Property == SweepProperty || change.Property == ForegroundProperty) && Foreground is LinearGradientBrush brush) {
            brush.StartPoint = new RelativePoint(Sweep, 0.5, RelativeUnit.Relative);
            brush.EndPoint = new RelativePoint(Sweep + 0.5, 0.5, RelativeUnit.Relative);
            InvalidateVisual();
        }
    }
}
