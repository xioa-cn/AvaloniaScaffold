using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Scaffold.Mvvm.Mvvm;
using System.Globalization;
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

    private void OnSettingsMenuLoaded(object? sender, RoutedEventArgs args) {
        if (sender is not ItemsControl items || DataContext is not MainPageViewModel vm) return;
        var lang = LangSource.Instance;
        var key = LangManager.Instance.CurrentLanguage;
        if (!LangSource.SupportedLanguages.Contains(key)) key = LangSource.SupportedLanguages[0];
        string language;
        try { language = CultureInfo.GetCultureInfo(key.Replace('_', '-')).NativeName; }
        catch (CultureNotFoundException) { language = key; }
        items.ItemsSource = new SettingsMenuEntry[] {
            new("Themes", lang.MainPage_Settings_Theme, ActualThemeVariant == ThemeVariant.Dark ? lang.ThemesSettings_Modes_Dark : lang.ThemesSettings_Modes_Light,
                Geometry.Parse("M12 2 A10 10 0 1 0 12 22 A10 10 0 1 0 12 2 Z M12 4 A8 8 0 0 1 12 20 Z"), true, vm.SettingsRoute != null),
            new(nameof(LanguageSettings), lang.MainPage_Settings_LanguageLabel, language,
                Geometry.Parse("M12 2 A10 10 0 1 0 12 22 A10 10 0 1 0 12 2 Z M10 4 Q6 12 10 20 Q4 18 4 13 H8 V11 H4 Q4 6 10 4 Z M14 4 Q20 6 20 11 H16 V13 H20 Q20 18 14 20 Q18 12 14 4 Z M12 5 Q15 12 12 19 Q9 12 12 5 Z"), true),
            new("Notifications", lang.MainPage_Settings_Notifications, "›", Geometry.Parse("M4 17 L6 14 V10 A6 6 0 0 1 18 10 V14 L20 17 V19 H4 Z M9 20 H15 A3 3 0 0 1 9 20 Z")),
            new("About", lang.MainPage_Settings_About, "›", Geometry.Parse("M12 2 A10 10 0 1 0 12 22 A10 10 0 1 0 12 2 Z M11 6 H13 V8 H11 Z M11 10 H13 V18 H11 Z"))
        };
    }

    private void OnSettingsEntryClick(object? sender, RoutedEventArgs args) {
        if (sender is not Button { DataContext: SettingsMenuEntry entry } || DataContext is not MainPageViewModel vm) return;
        var route = entry.Target == "Themes" ? vm.SettingsRoute : new Route { Title = entry.Label, Target = entry.Target, CanNavigate = true };
        if (route == null) return;
        SettingsButton.Flyout?.Hide();
        vm.NavigateCommand.Execute(route);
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

public sealed record SettingsMenuEntry(string Target, string Label, string Value, Geometry Icon, bool Divider = false, bool Enabled = true);