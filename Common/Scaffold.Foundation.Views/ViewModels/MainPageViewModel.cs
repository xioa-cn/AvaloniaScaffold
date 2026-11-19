using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.Models;
using Scaffold.Mvvm.Region;
using Scaffold.Serialization.JsonExtensions;
using CommunityToolkit.Mvvm.Input;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class MainPageViewModel : ViewModelBase, IAutomaticGeneration {
    [Inject] [FromContainer] private readonly IRegionManager _regions;
    private RouteGroup[] _groups = [];
    private Route? _current;
    private string? _search;
    private bool _collapsed;
    private string? _notice;
    public string Brand { get; private set; } = "Admin Portal";
    public string VersionLabel => $"V {typeof(MainPageViewModel).Assembly.GetName().Version?.ToString(3)}";
    public string? Notice { get => _notice; private set => SetProperty(ref _notice, value); }
    public bool Collapsed { get => _collapsed; set => SetProperty(ref _collapsed, value); }
    public string? Search {
        get => _search;
        set { if (SetProperty(ref _search, value)) OnPropertyChanged(nameof(VisibleGroups)); }
    }
    public IEnumerable<RouteGroup> VisibleGroups => string.IsNullOrWhiteSpace(Search) ? _groups :
        _groups.Select(group => group.Title.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase) ? group :
            group with { Items = group.Items.Where(item => item.Title.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray() })
            .Where(group => group.Items.Length != 0);

    [RelayCommand]
    private void Navigate(Route item) {
        if (!item.CanNavigate) return;
        if (!_regions.RequestNavigate("MainContent", item.Target!, result => {
            if (result.Result == true) {
                if (_current != null) _current.IsCurrent = false;
                _current = item;
                item.IsCurrent = true;
                Notice = null;
            } else Notice = result.Error?.Message;
            })) Notice = "内容区域尚未就绪。";
    }

    public static bool IsDesktop => Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime;

    [InjectionConstructor]
    [ScaffoldConstructor(ServiceKeyed = nameof(MainPageViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public partial MainPageViewModel();

    public void ConstructionInitialization() {
        JsonSerialization.ReadJson<SidebarConfig>(Path.Combine(AppContext.BaseDirectory, "router.json"), RouteJsonContext.Default.Options)
            .Match(config => {
                if (config.Groups == null || config.Groups.Any(group => group?.Title == null || group.Items == null || group.Items.Any(item => string.IsNullOrWhiteSpace(item?.Title)))) {
                    Notice = "router.json 中的菜单分组或条目不完整。";
                    return;
                }
                Brand = config.Brand ?? Brand;
                _groups = config.Groups;
            }, error => { Notice = $"无法读取 router.json：{error.Message}"; });
    }
}