using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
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

[Component]
public partial class MainPageViewModel : ViewModelBase, IAutomaticGeneration {
    [Inject] [FromContainer] private readonly IRegionManager _regions;
    [Inject] [FromContainer] private readonly ProjectModule _modules;
    [Inject] [FromContainer] private readonly UsingModuleKeys _moduleKeys;
    [Inject] [FromContainer] private readonly NavigationRegistry _navigation;
    private RouteGroup[] _groups = [];
    private Route? _current;
    private string? _search;
    private bool _collapsed;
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
    private async Task NavigateAsync(Route item) {
        if (item.IsFolder) {
            item.Toggle(Collapsed || !item.ShowChildren);
            Collapsed = false;
            return;
        }
        if (!item.Allowed || !item.CanNavigate) return;
        var result = await _regions.RequestNavigateAsync("MainContent", item.Target);
        if (result.Result == true) {
            if (_current != null) _current.IsCurrent = false;
            _current = item;
            item.IsCurrent = true;
            Notice = null;
        } else Notice = result.Error?.Message;
    }

    public static bool IsDesktop => Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime;
    public string AvatarInitial => UserAvatar.Initial(Scaffold.Authorization.Utils.Online.Shared.User);
    public string? AvatarGradeName => Scaffold.Authorization.Utils.Online.Shared.User?.GradeName;

    [InjectionConstructor]
    [ScaffoldConstructor(ServiceKeyed = nameof(MainPageViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public partial MainPageViewModel();

    public void ConstructionInitialization() {
        SidebarFile.Saved += LoadSidebar;
        Scaffold.Authorization.Utils.Online.Shared.UserChanged += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => {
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
                if (_current != null) {
                    _current = Leaves(_groups.SelectMany(group => group.Items)).FirstOrDefault(item => item.Target == _current.Target && item.Allowed);
                    if (_current != null) _current.IsCurrent = true;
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
