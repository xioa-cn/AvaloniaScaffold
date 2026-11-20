using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;
using Scaffold.Foundation.Views.Models;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<MainPageViewModel>(nameof(MainPageViewModel))]
public partial class MainPage : UserControl {
    private WindowState _stateBeforeFullScreen = WindowState.Normal;

    [ScaffoldConstructor(ServiceType = typeof(Control), ServiceKeyed = nameof(MainPage))]
    public MainPage() {
        InitializeComponent();
    }

    private void OnCompactGroupClick(object? sender, RoutedEventArgs args) {
        if (sender is not Button { DataContext: RouteGroup group } button || DataContext is not MainPageViewModel vm) return;
        var menu = new MenuFlyout { Placement = PlacementMode.RightEdgeAlignedTop };
        foreach (var route in group.Items.Where(route => route.Visible)) menu.Items.Add(CreateMenuItem(route, vm));
        menu.ShowAt(button);
    }

    private static MenuItem CreateMenuItem(Route route, MainPageViewModel vm) {
        var item = new MenuItem { IsEnabled = route.IsEnabled };
        item.Bind(MenuItem.HeaderProperty, new Avalonia.Data.Binding(nameof(PageCaption.Text)) { Source = route.Caption });
        if (route.IsFolder) {
            foreach (var child in route.Items.Where(child => child.Visible)) item.Items.Add(CreateMenuItem(child, vm));
        } else {
            item.Command = vm.NavigateCommand;
            item.CommandParameter = route;
        }
        return item;
    }

    private void OnHeaderPointerPressed(object? sender, PointerPressedEventArgs args) {
        if ((args.Source == HeaderArea || args.Source == HeaderHost) &&
            args.GetCurrentPoint(this).Properties.IsLeftButtonPressed &&
            TopLevel.GetTopLevel(this) is Window window) {
            window.BeginMoveDrag(args);
            args.Handled = true;
        }
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs args) {
        if (TopLevel.GetTopLevel(this) is Window window) window.WindowState = WindowState.Minimized;
    }

    private void OnMaximizeClick(object? sender, RoutedEventArgs args) {
        if (TopLevel.GetTopLevel(this) is Window window) {
            window.WindowState =
                window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }
    }

    private void OnFullScreenClick(object? sender, RoutedEventArgs args) {
        if (TopLevel.GetTopLevel(this) is not Window window) return;
        if (window.WindowState == WindowState.FullScreen) {
            window.WindowState = _stateBeforeFullScreen;
        }
        else {
            _stateBeforeFullScreen = window.WindowState;
            window.WindowState = WindowState.FullScreen;
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs args) => (TopLevel.GetTopLevel(this) as Window)?.Close();
}