using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<RouteViewModel>(nameof(RouteViewModel))]
public partial class RoutePage : UserControl {
    [ScaffoldConstructor(ServiceKeyed = nameof(RoutePage), ServiceType = typeof(Control))]
    public RoutePage() {
        InitializeComponent();
    }
}