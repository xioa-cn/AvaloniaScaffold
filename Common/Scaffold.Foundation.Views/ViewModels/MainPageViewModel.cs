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
    public string Brand { get; private set; } = "Admin Portal";
    public string VersionLabel => $"V {typeof(MainPageViewModel).Assembly.GetName().Version?.ToString(3)}";

    public string? Notice {
        get => _notice;
        private set => SetProperty(ref _notice, value);
    }

    public bool Collapsed {
        get => _collapsed;
        set => SetProperty(ref _collapsed, value);
    }

    public string? Search {
        get => _search;
        set {
            if (!SetProperty(ref _search, value)) return;
            var query = value?.Trim() ?? "";
            foreach (var group in _groups) group.Filter(query);
            OnPropertyChanged(nameof(VisibleGroups));
        }
    }

    public IEnumerable<RouteGroup> VisibleGroups => string.IsNullOrWhiteSpace(Search)
        ? _groups
        : _groups.Where(group => group.Items.Any(item => item.Visible));

    [RelayCommand]
    private async Task NavigateAsync(Route item) {
        if (item.IsFolder) {
            item.Toggle(Collapsed || !item.ShowChildren);
            Collapsed = false;
            return;
        }
        if (!item.CanNavigate) return;
        var result = await _regions.RequestNavigateAsync("MainContent", item.Target);
        if (result.Result == true) {
            if (_current != null) _current.IsCurrent = false;
            _current = item;
            item.IsCurrent = true;
            Notice = null;
        } else Notice = result.Error?.Message;
    }

    public static bool IsDesktop => Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime;

    [InjectionConstructor]
    [ScaffoldConstructor(ServiceKeyed = nameof(MainPageViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public partial MainPageViewModel();

    public void ConstructionInitialization() {
        JsonSerialization.ReadJson<SidebarConfig>(Path.Combine(AppContext.BaseDirectory, "router.json"),
                RouteJsonContext.Default.Options)
            .Match(config => {
                if (config.Groups == null || config.Groups.Any(group =>
                        group?.Title == null || group.Items == null || !group.Items.All(IsValid))) {
                    Notice = "router.json 中的菜单分组或条目不完整。";
                    return;
                }

                Brand = config.Brand ?? Brand;
                var modules = _modules.UsingModules;
                var containers =
                    _moduleKeys.Containers.ToDictionary(entry => entry.ContainerName, entry => entry.ModuleName);
                foreach (var item in Leaves(config.Groups.SelectMany(group => group.Items))) {
                    var module = containers.TryGetValue(item.Module, out var name)
                        ? modules?.GetValueOrDefault(name)
                        : null;
                    item.Icon = (module as INavIcon)?.Icon(item.Target) ?? new PathIcon
                        { Data = Geometry.Parse("M2,3 H14 V13 H2 Z M3,5 V12 H13 V5 Z") };
                    item.CanNavigate = module != null &&
                                       _navigation.MatchesRegistration(item.Target, item.Module, item.ServiceKey);
                }

                _groups = config.Groups;
            }, error => { Notice = $"无法读取 router.json：{error.Message}"; });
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