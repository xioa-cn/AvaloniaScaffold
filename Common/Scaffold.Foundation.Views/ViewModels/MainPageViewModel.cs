using Avalonia;
using System.Collections.ObjectModel;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.Models;
using Scaffold.Mvvm.Region;
using Scaffold.Mvvm.Module;
using Scaffold.Mvvm.Desktops;
using Scaffold.Mvvm.Navigation.Services;
using Avalonia.Controls;
using Avalonia.Media;
using Scaffold.Serialization.JsonExtensions;
using CommunityToolkit.Mvvm.Input;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

[Service]
public partial class MainPageViewModel : ViewModelBase, IAutomaticGeneration {
    [Inject] [FromContainer] private readonly IRegionManager _regions;
    [Inject] [FromContainer] private readonly ProjectModule _modules;
    [Inject] [FromContainer] private readonly UsingModuleKeys _moduleKeys;
    [Inject] [FromContainer] private readonly NavigationRegistry _navigation;
    [Inject] [FromContainer(ScaffoldFoundationViewsCfg.Module)] private readonly ILogger<MainPageViewModel> _logger;
    private RouteGroup[] _groups = [];
    private Route? _current;
    internal Route? CurrentTab => _current;
    private readonly Dictionary<string, Window> _detachedWindows = [];
    private readonly Route _home = new() { Title = "Workspace", Target = nameof(Windows.Welcome), CanNavigate = true,
        FixedCaption = PageCaption.Bind(nameof(LangSource.Welcome_Title), lang => lang.Welcome_Title) };
    public ObservableCollection<Route> OpenTabs { get; } = [];
    private string? _search;
    private bool _collapsed;
    private double _expandedSidebarWidth = 208;
    public double ExpandedSidebarWidth {
        get => _expandedSidebarWidth;
        set => SetProperty(ref _expandedSidebarWidth, Math.Clamp(value, 160, 480));
    }
    private string? _notice;
    private bool _invalidRoutes;
    private string? _readError;
    public string Brand { get; private set; } = "Admin Portal";
    public PageCaption BrandCaption { get; private set; } = PageCaption.ForNavigation("Admin Portal");
    public string VersionLabel => $"V {typeof(MainPageViewModel).Assembly.GetName().Version?.ToString(3)}";
    public IReadOnlyList<Route> SettingsRoutes { get; private set; } = [];
    public Route? WelcomeDemo => FindDemo(_groups.SelectMany(group => group.Items));
    private static Route? FindDemo(IEnumerable<Route> items) {
        foreach (var item in items.Where(item => item.Allowed)) {
            if (item.Target == nameof(Windows.BtnAuthDemoPage) && item.CanNavigate) return item;
            if (item.IsFolder && FindDemo(item.Items) is { } child) return child;
        }
        return null;
    }

    public string? Notice {
        get => _invalidRoutes ? LangSource.Instance.MainPage_Errors_InvalidRoutes : _readError != null
            ? string.Format(LangSource.Instance.MainPage_Errors_RouteReadError, _readError) : _notice;
        private set {
            _invalidRoutes = false;
            _readError = null;
            _notice = value;
            OnPropertyChanged();
        }
    }

    public bool Collapsed {
        get => _collapsed;
        set => SetProperty(ref _collapsed, value);
    }

    public string? Search {
        get => _search;
        set {
            if (!SetProperty(ref _search, value)) return;
            FilterGroups();
        }
    }

    public IEnumerable<RouteGroup> VisibleGroups => _groups.Where(group => group.Items.Any(item => item.Visible));

    private void FilterGroups() {
        var query = Search?.Trim() ?? "";
        foreach (var group in _groups) group.Filter(query);
        OnPropertyChanged(nameof(VisibleGroups));
        OnPropertyChanged(nameof(WelcomeDemo));
    }

    [RelayCommand]
    private void NavigateFromSidebar(Route item) {
        if (NavigateCommand.CanExecute(item)) NavigateCommand.Execute(item);
    }

    [RelayCommand]
    private async Task NavigateAsync(Route item) {
        if (item.IsFolder) {
            item.Toggle(Collapsed || !item.ShowChildren);
            Collapsed = false;
            return;
        }
        if (!item.Allowed || !item.CanNavigate) return;
        if (_detachedWindows.TryGetValue(item.Target, out var window)) {
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            window.Activate();
            return;
        }
        if (item.Target == _current?.Target) return;
        var result = await _regions.RequestNavigateAsync("MainContent", item.Target);
        if (result.Result == true) {
            var previous = _current;
            if (_current != null) _current.IsCurrent = false;
            var index = OpenTabs.ToList().FindIndex(tab => tab.Target == item.Target);
            if (index < 0) OpenTabs.Add(item);
            else if (OpenTabs[index] != item) OpenTabs[index] = item;
            _current = item;
            item.IsCurrent = true;
            Notice = null;
            LogPageSwitch(previous, item);
        } else Notice = result.Error?.Message;
    }

    private void LogPageSwitch(Route? previous, Route current) {
        if (previous == null || previous.Target == current.Target) return;
        _logger.LogWarning("页面切换：{FromPage} ({FromTarget}) → {ToPage} ({ToTarget})",
            previous.Caption.Text, previous.Target, current.Caption.Text, current.Target);
    }

    internal bool CanMoveTab(Route tab) => tab.CanCloseTab && tab.Allowed && OpenTabs.Contains(tab) &&
        !NavigateCommand.IsRunning && !CloseTabCommand.IsRunning && !_detachedWindows.ContainsKey(tab.Target);

    internal async Task MoveTabAsync(Route tab, Window owner, PixelPoint? position = null) {
        if (!CanMoveTab(tab) || !_regions.Regions.ContainsRegionWithName("MainContent")) {
            Notice = tab.CanCloseTab ? LangSource.Instance.TabMove_Unavailable : LangSource.Instance.TabMove_Home;
            return;
        }
        var region = _regions.Regions["MainContent"];
        Windows.DetachedTabWindow? window = null;
        Windows.SettingsAuthPage? authPage = null;
        try {
            if (region.GetView(tab.Target) is not Control page) return;
            authPage = _current == tab ? page as Windows.SettingsAuthPage : null;
            if (authPage != null) authPage.IsMovingBetweenWindows = true;
            if (_current == tab) {
                var index = OpenTabs.IndexOf(tab);
                await NavigateCommand.ExecuteAsync(OpenTabs[index == OpenTabs.Count - 1 ? index - 1 : index + 1]);
                if (_current == tab || !CanMoveTab(tab)) return;
            }
            owner.UpdateLayout();
            window = new Windows.DetachedTabWindow(tab.Icon) { Width = owner.ClientSize.Width, Height = owner.ClientSize.Height,
                Position = position ?? owner.Position };
            window.Bind(Window.TitleProperty, new Avalonia.Data.Binding(nameof(PageCaption.Text)) { Source = tab.Caption });
            window.Page = page;
            window.ReturnRequested += async (_, _) => await ReturnTabAsync(tab, window, owner);
            void OnMainWindowClosed(object? sender, EventArgs args) => window.Close();
            window.Closed += (_, _) => {
                owner.Closed -= OnMainWindowClosed;
                window.Page = null;
                _detachedWindows.Remove(tab.Target);
            };
            window.Show();
            owner.Closed += OnMainWindowClosed;
            window.Activate();
            _detachedWindows.Add(tab.Target, window);
            OpenTabs.Remove(tab);
        } catch (Exception error) {
            window?.Close();
            Notice = error.Message;
        } finally {
            if (authPage != null) authPage.IsMovingBetweenWindows = false;
        }
    }

    private async Task ReturnTabAsync(Route tab, Windows.DetachedTabWindow window, Window owner) {
        if (window.Page is not { } page || !tab.Allowed || NavigateCommand.IsRunning || CloseTabCommand.IsRunning) return;
        var authPage = page as Windows.SettingsAuthPage;
        if (authPage != null) authPage.IsMovingBetweenWindows = true;
        try {
            window.Page = null;
            window.UpdateLayout();
            _detachedWindows.Remove(tab.Target);
            await NavigateCommand.ExecuteAsync(tab);
            if (_current == tab) {
                window.Close();
                if (owner.WindowState == WindowState.Minimized) owner.WindowState = WindowState.Normal;
                owner.Activate();
            }
        } catch (Exception error) {
            Notice = error.Message;
        } finally {
            if (_current != tab && window.IsVisible) {
                window.Page = page;
                _detachedWindows[tab.Target] = window;
            }
            if (authPage != null) authPage.IsMovingBetweenWindows = false;
        }
    }

    internal bool IsTabUnmodified(Route tab) {
        if (!_regions.Regions.ContainsRegionWithName("MainContent")) return false;
        try {
            var view = _regions.Regions["MainContent"].GetView(tab.Target);
            return view is not ITabEditState { HasChanges: true } &&
                   view is not StyledElement { DataContext: ITabEditState { HasChanges: true } };
        } catch (KeyNotFoundException) { return true; }
    }

    [RelayCommand]
    private async Task CloseTabAsync(Route tab) {
        var index = OpenTabs.IndexOf(tab);
        if (index <= 0 || NavigateCommand.IsRunning) return;
        if (_current == tab) {
            await NavigateCommand.ExecuteAsync(OpenTabs[index == OpenTabs.Count - 1 ? index - 1 : index + 1]);
            if (_current == tab) return;
        }
        OpenTabs.Remove(tab);
    }

    public static bool IsDesktop => Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime;
    public string? CurrentUserName => Scaffold.Authorization.Utils.Online.Shared.User?.Name;
    public string AvatarInitial => UserAvatar.Initial(Scaffold.Authorization.Utils.Online.Shared.User);
    public string? AvatarGradeName => Scaffold.Authorization.Utils.Online.Shared.User?.GradeName;

    [InjectionConstructor]
    [ScaffoldConstructor(ServiceKeyed = nameof(MainPageViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public partial MainPageViewModel();

    public void ConstructionInitialization() {
        ResetTabs();
        SidebarFile.Saved += LoadSidebar;
        Scaffold.Authorization.Utils.Online.Shared.UserChanged += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => {
            ResetTabs();
            OnPropertyChanged(nameof(CurrentUserName));
            OnPropertyChanged(nameof(AvatarInitial));
            OnPropertyChanged(nameof(AvatarGradeName));
            FilterGroups();
        });
        LangSource.Instance.PropertyChanged += (_, args) => {
            if ((_invalidRoutes && args.PropertyName == nameof(LangSource.MainPage_Errors_InvalidRoutes)) ||
                (_readError != null && args.PropertyName == nameof(LangSource.MainPage_Errors_RouteReadError)))
                OnPropertyChanged(nameof(Notice));
            if (args.PropertyName == nameof(LangSource.MainPage_Navigation_Brand)) {
                BrandCaption.Refresh();
                foreach (var group in _groups) { group.Caption.Refresh(); RefreshCaptions(group.Items); }
                FilterGroups();
            }
        };
        LoadSidebar();
    }

    private void ResetTabs() {
        var previous = _current;
        foreach (var window in _detachedWindows.Values.ToArray()) window.Close();
        if (_current != null) _current.IsCurrent = false;
        OpenTabs.Clear();
        OpenTabs.Add(_home);
        _current = _home;
        _home.IsCurrent = true;
        if (_regions.Regions.ContainsRegionWithName("MainContent")) {
            var region = _regions.Regions["MainContent"];
            foreach (var view in region.Views.ToArray()) region.Remove(view);
        }
        LogPageSwitch(previous, _home);
    }

    private static void RefreshCaptions(Route[] items) {
        foreach (var item in items) { item.Caption.Refresh(); RefreshCaptions(item.Items); }
    }

    private void LoadSidebar() {
        try {
                var document = SidebarFile.Read();
                if (document["groups"] is System.Text.Json.Nodes.JsonArray groups)
                    SidebarFile.ExcludeSettings(groups, SidebarFile.SettingsTargets());
                var settings = SettingPage.All.Select(page => page.ToRoute(document["settings"]?.AsArray())).ToArray();
                var config = System.Text.Json.JsonSerializer.Deserialize(document, RouteJsonContext.Default.SidebarConfig)
                    ?? throw new InvalidDataException(LangSource.Instance.RouteEditor_InvalidFile);
                if (config.Groups == null || config.Groups.Any(group =>
                        group?.Title == null || group.Items == null || !group.Items.All(IsValid))) {
                    _invalidRoutes = true;
                    OnPropertyChanged(nameof(Notice));
                    return;
                }

                Brand = config.Brand ?? Brand;
                BrandCaption = PageCaption.ForNavigation(Brand, config.BrandTitles);
                OnPropertyChanged(nameof(BrandCaption));
                var modules = _modules.UsingModules;
                var containers =
                    _moduleKeys.Containers.ToDictionary(entry => entry.ContainerName, entry => entry.ModuleName);
                foreach (var item in Leaves(config.Groups.SelectMany(group => group.Items)).Concat(settings)) {
                    var module = containers.TryGetValue(item.Module, out var name)
                        ? modules?.GetValueOrDefault(name)
                        : null;
                    item.Icon = (module as INavIcon)?.Icon(item.Target) ??
                        Geometry.Parse("M2,3 H14 V13 H2 Z M3,5 V12 H13 V5 Z");
                    item.CanNavigate = module != null &&
                                       _navigation.MatchesRegistration(item.Target, item.Module, item.ServiceKey);
                }

                _groups = config.Groups;
                SettingsRoutes = settings;
                var routes = Leaves(_groups.SelectMany(group => group.Items)).Concat(settings).ToLookup(item => item.Target);
                for (var index = OpenTabs.Count - 1; index > 0; index--) {
                    var old = OpenTabs[index];
                    var replacement = routes[old.Target].FirstOrDefault(item => item.Allowed && item.CanNavigate);
                    if (replacement == null) {
                        if (old.Module.Length == 0 && old.Allowed && !routes.Contains(old.Target)) continue;
                        if (old == _current) { ResetTabs(); break; }
                        OpenTabs.RemoveAt(index);
                    } else {
                        if (old == _current) { old.IsCurrent = false; replacement.IsCurrent = true; _current = replacement; }
                        OpenTabs[index] = replacement;
                    }
                }
                FilterGroups();
        } catch (Exception error) {
                _readError = error.Message;
                OnPropertyChanged(nameof(Notice));
        }
    }

    private static bool IsValid(Route? item) => !string.IsNullOrWhiteSpace(item?.Title) && item.Items != null &&
        (item.IsFolder ? item.Items.All(IsValid) : !string.IsNullOrWhiteSpace(item.Module) && !string.IsNullOrWhiteSpace(item.Target));

    private static IEnumerable<Route> Leaves(IEnumerable<Route> items) {
        foreach (var item in items) {
            if (!item.IsFolder) yield return item;
            else foreach (var child in Leaves(item.Items)) yield return child;
        }
    }
}
