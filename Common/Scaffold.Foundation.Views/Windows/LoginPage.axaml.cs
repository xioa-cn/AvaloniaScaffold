using Avalonia.Controls;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Interactivity;
using Avalonia.Media;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<LoginViewModel>(nameof(LoginViewModel))]
public partial class LoginPage : UserControl {
    [ScaffoldConstructor(ServiceType = typeof(Control), ServiceLifetime = ServiceLifetime.Transient,
        ServiceKeyed = nameof(LoginPage))]
    public LoginPage() {
        InitializeComponent();
        Cover.RenderTransform = _slide;
        SizeChanged += (_, _) => UpdateLayout(false);
    }

    private bool _options;
    private readonly TranslateTransform _slide = new();
    private readonly Transitions _slideMotion = [new DoubleTransition {
        Property = TranslateTransform.XProperty, Duration = TimeSpan.FromMilliseconds(420), Easing = new CubicEaseInOut()
    }];

    private void TogglePane(object? sender, RoutedEventArgs args) {
        _options = !_options;
        UpdateLayout(true);
        if (!_options) AccountBox.Focus();
        else RegisterAccountBox.Focus();
    }

    private void UpdateLayout(bool animate) {
        var compact = Bounds.Width < 640;
        Cover.IsVisible = !compact;
        Grid.SetColumn(OptionsPane, compact ? 0 : 1);
        Grid.SetColumnSpan(OptionsPane, compact ? 2 : 1);
        Grid.SetColumnSpan(SignInPane, compact ? 2 : 1);
        CompactOptions.IsVisible = CompactBack.IsVisible = compact;
        SignInPane.IsVisible = OptionsLabel.IsVisible = !_options;
        OptionsPane.IsVisible = BackLabel.IsVisible = _options;
        _slide.Transitions = animate && !compact ? _slideMotion : null;
        _slide.X = !compact && _options ? -Bounds.Width / 2 : 0;
    }
}
