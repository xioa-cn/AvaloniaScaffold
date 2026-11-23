using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Scaffold.Foundation.Views.ViewModels;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;

namespace Scaffold.Foundation.Views.Windows;

[Component]
public partial class Welcome : UserControl {
    [ScaffoldConstructor(ServiceKeyed = nameof(Welcome), ServiceType = typeof(Control),
        ServiceLifetime = ServiceLifetime.Singleton)]
    public Welcome() {
        InitializeComponent();
        var copy = this.FindControl<StackPanel>("Copy")!;
        var artwork = this.FindControl<Viewbox>("Artwork")!;
        var headline = this.FindControl<TextBlock>("Headline")!;
        SizeChanged += (_, change) => {
            var narrow = change.NewSize.Width < 700;
            Grid.SetColumnSpan(copy, narrow ? 2 : 1);
            Grid.SetRow(artwork, narrow ? 1 : 0);
            Grid.SetColumn(artwork, narrow ? 0 : 1);
            Grid.SetColumnSpan(artwork, narrow ? 2 : 1);
            copy.Margin = narrow ? new Thickness(24, 28, 24, 8) : new Thickness(56, 36, 8, 36);
            headline.FontSize = Math.Clamp(change.NewSize.Width * 0.035, 28, 40);
            artwork.MaxHeight = narrow ? 260 : 550;
        };
    }
    private void Start(object? sender, RoutedEventArgs args) => this.FindAncestorOfType<MainPage>()?.FocusMenuSearch();
    private void Demo(object? sender, RoutedEventArgs args) {
        if (DataContext is MainPageViewModel { WelcomeDemo: { } route } vm) vm.NavigateCommand.Execute(route);
    }
}