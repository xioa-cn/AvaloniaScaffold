using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Scaffold.Authorization.Utils;
using Avalonia.Media;
using Avalonia.Styling;
using Scaffold.Mvvm.Mvvm;
using System.Globalization;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;
using Scaffold.Foundation.Views.Models;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.Windows;

public delegate Control CreateLoginPage();

[Component]
[ScaffoldView<MainPageViewModel>(nameof(MainPageViewModel))]
public partial class MainPage : UserControl {

    [ScaffoldConstructor(ServiceType = typeof(Control), ServiceKeyed = nameof(MainPage))]
    public MainPage(CreateLoginPage createLoginPage) {
        _createLoginPage = createLoginPage;
        InitializeComponent();
        SidebarHoverArea.RenderTransform = new TranslateTransform();
        HorizontalNavigation.RenderTransform = new TranslateTransform();
        BreadcrumbArea.RenderTransform = new TranslateTransform();
        SidebarHoverArea.PropertyChanged += (_, change) => {
            if (change.Property == IsVisibleProperty && !SidebarHoverArea.IsVisible && DataContext is MainPageViewModel vm)
                vm.Search = null;
        };
        AttachedToVisualTree += (_, _) => {
            MainLayoutPreference.Current.PropertyChanged += OnLayoutPreferenceChanged;
            _shortcutWindow = TopLevel.GetTopLevel(this) as Window;
            _shortcutWindow?.AddHandler(KeyDownEvent, OnMoveTabShortcut, RoutingStrategies.Tunnel, handledEventsToo: true);
        };
        DetachedFromVisualTree += (_, _) => {
            ClearTabDrag();
            _currentTabHeader = null;
            _lastTabLayout = null;
            MainLayoutPreference.Current.PropertyChanged -= OnLayoutPreferenceChanged;
            _layoutMotion?.Cancel();
            _shortcutWindow?.RemoveHandler(KeyDownEvent, OnMoveTabShortcut);
            _shortcutWindow = null;
        };
        AddHandler(KeyDownEvent, OnCloseTabShortcut, RoutingStrategies.Tunnel);
        BreadcrumbArea.AddHandler(PointerWheelChangedEvent, OnTabWheel, RoutingStrategies.Tunnel);
        BreadcrumbArea.AddHandler(PointerPressedEvent, OnTabDragPressed, RoutingStrategies.Tunnel);
        BreadcrumbArea.AddHandler(PointerMovedEvent, OnTabDragMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        BreadcrumbArea.AddHandler(PointerReleasedEvent, OnTabDragReleased, RoutingStrategies.Tunnel);
    }

    private (IPointer Pointer, Button Header, Route Tab, Point Start)? _tabDrag;

    private void OnTabDragPressed(object? sender, PointerPressedEventArgs args) {
        if (args.Pointer.Type != PointerType.Mouse || args.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed ||
            DataContext is not MainPageViewModel vm || args.Source is not Visual source) return;
        var header = source as Button ?? Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<Button>(source);
        if (header is not { DataContext: Route tab } || !header.Classes.Contains("tabHeader") || !vm.CanMoveTab(tab)) return;
        _tabDrag = (args.Pointer, header, tab, args.GetPosition(BreadcrumbArea));
        header.PointerCaptureLost += OnTabDragCaptureLost;
        args.Pointer.Capture(header);
    }

    private void OnTabDragCaptureLost(object? sender, PointerCaptureLostEventArgs args) {
        if (_tabDrag is { } drag && drag.Pointer == args.Pointer) ClearTabDrag();
    }

    private void ClearTabDrag() {
        if (_tabDrag is { } drag) drag.Header.PointerCaptureLost -= OnTabDragCaptureLost;
        _tabDrag = null;
        TabDragPreview.IsOpen = false;
    }

    private static bool PastDragThreshold(Point start, Point point) => new Vector(point.X - start.X, point.Y - start.Y).Length >= 8;

    private void OnTabDragMoved(object? sender, PointerEventArgs args) {
        if (_tabDrag is not { } drag || drag.Pointer != args.Pointer) return;
        var point = args.GetPosition(BreadcrumbArea);
        if (!TabDragPreview.IsOpen) {
            if (!PastDragThreshold(drag.Start, point)) return;
            TabDragCaption.Text = drag.Tab.Caption.Text;
        }
        TabDragFrame.BorderThickness = new Thickness(new Rect(BreadcrumbArea.Bounds.Size).Contains(point) ? 1 : 2);
        TabDragPreview.HorizontalOffset = point.X + 14;
        TabDragPreview.VerticalOffset = point.Y + 16;
        TabDragPreview.IsOpen = true;
    }

    private async void OnTabDragReleased(object? sender, PointerReleasedEventArgs args) {
        if (_tabDrag is not { } drag || drag.Pointer != args.Pointer || args.InitialPressMouseButton != MouseButton.Left) return;
        ClearTabDrag();
        var point = args.GetPosition(BreadcrumbArea);
        if (new Rect(BreadcrumbArea.Bounds.Size).Contains(point) || !PastDragThreshold(drag.Start, point) ||
            TopLevel.GetTopLevel(this) is not Window owner || DataContext is not MainPageViewModel vm || !vm.CanMoveTab(drag.Tab)) return;
        var position = BreadcrumbArea.PointToScreen(point - new Vector(48, 16));
        args.Handled = true;
        args.Pointer.Capture(null);
        await vm.MoveTabAsync(drag.Tab, owner, position);
    }

    private readonly CreateLoginPage _createLoginPage;
    private CancellationTokenSource? _layoutMotion;

    private async void OnLayoutPreferenceChanged(object? sender, PropertyChangedEventArgs args) {
        if (args.PropertyName != nameof(MainLayoutPreference.Mode)) return;
        _layoutMotion?.Cancel();
        using var motion = new CancellationTokenSource();
        _layoutMotion = motion;
        var mode = MainLayoutPreference.Current.Mode;
        var offset = mode switch {
            MainLayoutMode.AsideContent => new Vector(-24, 0),
            MainLayoutMode.HeaderContent => new Vector(0, -18),
            _ => new Vector(0, 18)
        };
        try {
            await Task.WhenAll(
                RevealLayoutPart(mode == MainLayoutMode.AsideContent ? SidebarHoverArea : HorizontalNavigation, offset, motion.Token),
                RevealLayoutPart(BreadcrumbArea, new Vector(0, mode == MainLayoutMode.HeaderContent ? 10 : -10), motion.Token));
        }
        catch (OperationCanceledException) when (motion.IsCancellationRequested) { }
        finally {
            if (ReferenceEquals(_layoutMotion, motion)) _layoutMotion = null;
        }
    }

    private static Task RevealLayoutPart(Control target, Vector offset, CancellationToken token) => new Animation {
        Duration = TimeSpan.FromMilliseconds(600), Easing = new SineEaseInOut(),
        Children = {
            new KeyFrame { Cue = new Cue(0), Setters = {
                new Setter(OpacityProperty, 0.1d), new Setter(TranslateTransform.XProperty, offset.X), new Setter(TranslateTransform.YProperty, offset.Y)
            } },
            new KeyFrame { Cue = new Cue(1), Setters = {
                new Setter(OpacityProperty, 1d), new Setter(TranslateTransform.XProperty, 0d), new Setter(TranslateTransform.YProperty, 0d)
            } }
        }
    }.RunAsync(target, token);
    private IPointer? _resizePointer;
    private double _resizeStartX, _resizeStartWidth;

    private void OnSidebarResizePressed(object? sender, PointerPressedEventArgs args) {
        if (_resizePointer != null || sender is not Border grip || DataContext is not MainPageViewModel { Collapsed: false } ||
            !args.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _resizeStartX = args.GetPosition(this).X;
        _resizeStartWidth = NavigationArea.Bounds.Width;
        _resizePointer = args.Pointer;
        NavigationArea.Classes.Add("resizing");
        args.Pointer.Capture(grip);
        args.Handled = true;
    }

    private void OnSidebarResizeMoved(object? sender, PointerEventArgs args) {
        if (args.Pointer != _resizePointer || DataContext is not MainPageViewModel { Collapsed: false } vm) return;
        vm.ExpandedSidebarWidth = Math.Min(_resizeStartWidth + args.GetPosition(this).X - _resizeStartX, Bounds.Width * 0.5);
        args.Handled = true;
    }

    private void OnSidebarResizeReleased(object? sender, PointerReleasedEventArgs args) {
        if (args.Pointer != _resizePointer) return;
        args.Pointer.Capture(null);
        args.Handled = true;
    }

    private void OnSidebarResizeCaptureLost(object? sender, PointerCaptureLostEventArgs args) {
        if (args.Pointer != _resizePointer) return;
        _resizePointer = null;
        NavigationArea.Classes.Remove("resizing");
    }

    private Window? _shortcutWindow;
    private static readonly KeyGesture MoveTabGesture = new(Key.O, KeyModifiers.Control);
    private async void OnMoveTabShortcut(object? sender, KeyEventArgs args) {
        if (!MoveTabGesture.Matches(args) || !IsEffectivelyVisible || sender is not Window owner || DataContext is not MainPageViewModel vm) return;
        args.Handled = true;
        if (vm.OpenTabs.FirstOrDefault(tab => tab.IsCurrent) is { } current) await vm.MoveTabAsync(current, owner);
    }

    private void OnCloseTabShortcut(object? sender, KeyEventArgs args) {
        if (args.KeyModifiers != KeyModifiers.Control || args.Key != Key.F4 || DataContext is not MainPageViewModel vm ||
            vm.OpenTabs.FirstOrDefault(tab => tab.IsCurrent && tab.CanCloseTab) is not { } current || !vm.CloseTabCommand.CanExecute(current)) return;
        args.Handled = true;
        vm.CloseTabCommand.Execute(current);
    }

    private void OnTabContextRequested(object? sender, ContextRequestedEventArgs args) {
        if (sender is not Border { DataContext: Route anchor } tab || DataContext is not MainPageViewModel vm) return;
        var menu = new ContextMenu { Placement = PlacementMode.Pointer };
        var lang = LangSource.Instance;
        Add(lang.Workspace_Close, route => route == anchor, new KeyGesture(Key.F4, KeyModifiers.Control));
        Add(lang.Workspace_CloseOthers, route => route != anchor);
        Add(lang.Workspace_CloseAll, _ => true);
        Add(lang.Workspace_CloseUnmodified, vm.IsTabUnmodified);
        Add(lang.Workspace_CloseLeft, route => vm.OpenTabs.IndexOf(route) < vm.OpenTabs.IndexOf(anchor));
        Add(lang.Workspace_CloseRight, route => vm.OpenTabs.IndexOf(route) > vm.OpenTabs.IndexOf(anchor));
        menu.Items.Add(new Separator());
        var owner = TopLevel.GetTopLevel(this) as Window;
        var move = new MenuItem { Header = lang.Workspace_MoveToWindow, InputGesture = MoveTabGesture, IsEnabled = owner != null && vm.CanMoveTab(anchor) };
        move.Click += async (_, _) => {
            if (owner != null) await vm.MoveTabAsync(anchor, owner);
        };
        menu.Items.Add(move);
        args.Handled = true;
        menu.Open(tab);

        void Add(string header, Func<Route, bool> matches, KeyGesture? gesture = null) {
            bool Eligible(Route route) => route.CanCloseTab && matches(route);
            var item = new MenuItem { Header = header, InputGesture = gesture, IsEnabled = vm.OpenTabs.Any(Eligible) };
            item.Click += async (_, _) => {
                if (!vm.OpenTabs.Contains(anchor)) return;
                foreach (var target in vm.OpenTabs.Where(Eligible).OrderBy(route => route.IsCurrent).ToArray()) {
                    if (vm.CloseTabCommand.CanExecute(target)) await vm.CloseTabCommand.ExecuteAsync(target);
                }
            };
            menu.Items.Add(item);
        }
    }

    private void OnTabWheel(object? sender, PointerWheelEventArgs args) {
        if (args.Delta.X != 0 || args.Delta.Y == 0 || args.KeyModifiers != KeyModifiers.None) return;
        var maximum = TabScroller.ScrollBarMaximum.X;
        if (maximum <= 0) return;
        var offset = TabScroller.Offset;
        var target = Math.Clamp(offset.X - args.Delta.Y * 48, 0, maximum);
        if (target == offset.X) return;
        TabScroller.Offset = new Vector(target, offset.Y);
        args.Handled = true;
    }

    private (Route Route, double Left, double Width, double Viewport, double Extent)? _lastTabLayout;
    private Border? _currentTabHeader;
    private void OnWorkspaceTabLayoutUpdated(object? sender, EventArgs args) {
        if (sender is not ItemsControl tabs || DataContext is not MainPageViewModel { CurrentTab: { } route }) return;
        if (_currentTabHeader?.DataContext != route || !_currentTabHeader.IsAttachedToVisualTree())
            _currentTabHeader = (tabs.ContainerFromItem(route) as ContentPresenter)?.Child as Border;
        if (_currentTabHeader is not { } tab) return;
        var viewport = TabScroller.Viewport.Width;
        var extent = TabScroller.Extent.Width;
        if (viewport <= 0 || tab.Bounds.Width <= 0 || tab.TranslatePoint(default, TabIndicator) is not { } position) return;
        var layout = (route, position.X, tab.Bounds.Width, viewport, extent);
        if (_lastTabLayout == layout) return;
        _lastTabLayout = layout;
        TabIndicator.Follow(position.X, tab.Bounds.Width);
        const double gutter = 6;
        var left = position.X - gutter;
        var right = position.X + tab.Bounds.Width + gutter;
        var offset = TabScroller.Offset.X;
        var target = left < offset || right - left > viewport ? left : Math.Max(offset, right - viewport);
        target = Math.Clamp(target, 0, Math.Max(0, extent - viewport));
        if (target != offset) TabScroller.Offset = new Avalonia.Vector(target, 0);
    }
    internal void FocusMenuSearch() {
        if (!MainLayoutPreference.Current.IsAside || DataContext is not MainPageViewModel vm) return;
        vm.Collapsed = false;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => MenuSearch.Focus(), Avalonia.Threading.DispatcherPriority.Loaded);
    }

    private void OnAccountMenuLoaded(object? sender, RoutedEventArgs args) {
        AccountEntries.ItemTemplate = PanelEntries.ItemTemplate;
        RefreshAccountEntries();
    }

    private void OpenLoginPage() {
        AccountButton.Flyout?.Hide();
        var page = _createLoginPage();
        if (page.DataContext is LoginViewModel login) login.DisableAutomaticLogin();
        if (Avalonia.Application.Current?.ApplicationLifetime is ISingleViewApplicationLifetime single)
            single.MainView = page;
        else if (TopLevel.GetTopLevel(this) is Window window) window.Content = page;
    }

    private void OnSettingsMenuLoaded(object? sender, RoutedEventArgs args) => RefreshEntries();

    private void RefreshEntries() {
        if (DataContext is not MainPageViewModel vm) return;
        var lang = LangSource.Instance;
        var key = LangManager.Instance.CurrentLanguage;
        if (!LangSource.SupportedLanguages.Contains(key)) key = LangSource.SupportedLanguages[0];
        string language;
        try {
            language = CultureInfo.GetCultureInfo(key.Replace('_', '-')).NativeName;
        }
        catch (CultureNotFoundException) {
            language = key;
        }

        var theme = ActualThemeVariant == ThemeVariant.Dark ? lang.ThemesSettings_Modes_Dark : lang.ThemesSettings_Modes_Light;
        SettingsMenuEntry[] entries = [
            .. vm.SettingsRoutes.Where(route => route.Allowed).Select(route => new SettingsMenuEntry(route.Target,
                route.Caption.Text,
                route.Target == "Themes" ? theme : "›", route.Icon, true, route.CanNavigate, route)),
            new(nameof(LanguageSettings), lang.MainPage_Settings_LanguageLabel, language,
                Geometry.Parse(
                    "M12 2 A10 10 0 1 0 12 22 A10 10 0 1 0 12 2 Z M10 4 Q6 12 10 20 Q4 18 4 13 H8 V11 H4 Q4 6 10 4 Z M14 4 Q20 6 20 11 H16 V13 H20 Q20 18 14 20 Q18 12 14 4 Z M12 5 Q15 12 12 19 Q9 12 12 5 Z"),
                true),
            new("Notifications", lang.MainPage_Settings_Notifications, "›",
                Geometry.Parse("M4 17 L6 14 V10 A6 6 0 0 1 18 10 V14 L20 17 V19 H4 Z M9 20 H15 A3 3 0 0 1 9 20 Z")),
            new("About", lang.MainPage_Settings_About, "›",
                Geometry.Parse("M12 2 A10 10 0 1 0 12 22 A10 10 0 1 0 12 2 Z M11 6 H13 V8 H11 Z M11 10 H13 V18 H11 Z"))
        ];
        PanelEntries.ItemsSource = entries.Where(entry => entry.Route != null || !vm.SettingsRoutes.Any(route => route.Target == entry.Target)).ToArray();
    }

    private void RefreshAccountEntries() {
        var lang = LangSource.Instance;
        var signedIn = Online.Shared.User != null;
        AccountEntries.ItemsSource = new SettingsMenuEntry[] {
            new("SignIn", lang.Login_Submit, signedIn ? lang.AccountMenu_SignedIn : "›", Geometry.Parse("M3 11H13L9 7L11 5L18 12L11 19L9 17L13 13H3Z"), true,
                !signedIn),
            new("Profile", lang.AccountMenu_Profile, "›",
                Geometry.Parse("M8,1 A3,3 0 1 0 8,7 A3,3 0 1 0 8,1 Z M1,15 C1,7 15,7 15,15 Z"), true, signedIn),
            new("SignOut", lang.AccountMenu_SignOut, "›",
                Geometry.Parse("M2 3H11V5H4V19H11V21H2Z M9 11H17L14 8L16 6L22 12L16 18L14 16L17 13H9Z"), false,
                signedIn)
        };
    }

    private void OnSettingsEntryClick(object? sender, RoutedEventArgs args) {
        if (sender is not Button { DataContext: SettingsMenuEntry entry } ||
            DataContext is not MainPageViewModel vm) return;
        var user = Online.Shared.User;
        switch (entry.Target) {
            case "SignIn":
                if (user == null) OpenLoginPage();
                return;
            case "Profile":
                if (user == null) return;
                AccountButton.Flyout?.Hide();
                vm.NavigateCommand.Execute(new Route { Title = entry.Label, Target = nameof(ProfilePage), CanNavigate = true });
                return;
            case "SignOut":
                if (user == null) return;
                Online.Shared.SignOut();
                OpenLoginPage();
                return;
        }

        var route = entry.Route ?? CreateSettingsRoute(entry);
        if (!route.CanNavigate) return;
        SettingsButton.Flyout?.Hide();
        vm.NavigateCommand.Execute(route);
    }

    private static Route CreateSettingsRoute(SettingsMenuEntry entry) {
        var caption = entry.Target switch {
            nameof(LanguageSettings) => PageCaption.Bind(nameof(LangSource.MainPage_Settings_LanguageLabel),
                lang => lang.MainPage_Settings_LanguageLabel),
            "Notifications" => PageCaption.Bind(nameof(LangSource.MainPage_Settings_Notifications),
                lang => lang.MainPage_Settings_Notifications),
            "About" => PageCaption.Bind(nameof(LangSource.MainPage_Settings_About),
                lang => lang.MainPage_Settings_About),
            _ => PageCaption.ForNavigation(entry.Label)
        };
        return new Route { Title = entry.Label, FixedCaption = caption, Target = entry.Target, CanNavigate = entry.Enabled };
    }

    private static PlacementMode NavigationPlacement => MainLayoutPreference.Current.Mode switch {
        MainLayoutMode.HeaderContent => PlacementMode.Bottom,
        MainLayoutMode.BottomContent => PlacementMode.Top,
        _ => PlacementMode.RightEdgeAlignedTop
    };

    private void OnHorizontalSettings(object? sender, RoutedEventArgs args) => ShowHorizontalFlyout(sender, SettingsButton);
    private void OnHorizontalAccount(object? sender, RoutedEventArgs args) => ShowHorizontalFlyout(sender, AccountButton);

    private static void ShowHorizontalFlyout(object? sender, Button source) {
        if (sender is not Button anchor || source.Flyout is not Flyout flyout) return;
        var originalPlacement = flyout.Placement;
        var originalOffset = flyout.HorizontalOffset;
        flyout.Placement = NavigationPlacement;
        flyout.HorizontalOffset = 0;
        flyout.Closed += Restore;
        flyout.ShowAt(anchor);
        void Restore(object? _, EventArgs args) {
            flyout.Closed -= Restore;
            flyout.Placement = originalPlacement;
            flyout.HorizontalOffset = originalOffset;
        }
    }

    private void OnCompactGroupClick(object? sender, RoutedEventArgs args) {
        if (sender is not Button { DataContext: RouteGroup group } button ||
            DataContext is not MainPageViewModel vm) return;
        var menu = new MenuFlyout { Placement = NavigationPlacement };
        foreach (var route in group.Items.Where(route => route.Visible)) menu.Items.Add(CreateMenuItem(route, vm));
        menu.ShowAt(button);
    }

    private static MenuItem CreateMenuItem(Route route, MainPageViewModel vm) {
        var item = new MenuItem {
            IsEnabled = route.IsEnabled,
            Icon = new PathIcon {
                Width = 15, Height = 15,
                Data = route.IsFolder ? FoundationModule.FolderIconGeometry : route.Icon
            }
        };
        item.Bind(MenuItem.HeaderProperty,
            new Avalonia.Data.Binding(nameof(PageCaption.Text)) { Source = route.Caption });
        if (route.IsFolder) {
            foreach (var child in route.Items.Where(child => child.Visible)) item.Items.Add(CreateMenuItem(child, vm));
        }
        else {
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

}

public sealed record SettingsMenuEntry(
    string Target,
    string Label,
    string Value,
    Geometry? Icon,
    bool Divider = false,
    bool Enabled = true,
    Route? Route = null);
