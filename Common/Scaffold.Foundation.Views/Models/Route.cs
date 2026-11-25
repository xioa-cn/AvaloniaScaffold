using System.Text.Json.Serialization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Scaffold.Foundation.Views.Models;

public sealed class Route : ObservableObject {
    public required string Title { get; init; }
    public Dictionary<string,string>? Titles { get; init; }
    public int[]? AllowedLevels { get; init; }
    [JsonIgnore] public bool Allowed => IsAllowed(Target, AllowedLevels);
    internal static bool IsAllowed(string target, int[]? levels) => Scaffold.Authorization.Utils.Online.Shared.IsSuperuser ||
        (!IsSuperuserOnly(target) && (levels == null || Scaffold.Authorization.Utils.Online.Shared.User is { } user && levels.Contains(user.Level)));
    internal static bool IsSuperuserOnly(string target) => target is nameof(Windows.SettingsAuthPage) or nameof(Windows.ModulePage) or nameof(Windows.LoggerSettingsPage);
    internal PageCaption? FixedCaption { get; init; }
    [JsonIgnore] public PageCaption Caption => field ??= FixedCaption ?? PageCaption.ForNavigation(Title, Titles);
    public string Module { get; init; } = "";
    public string Target { get; init; } = "";
    public Route[] Items { get; init => field = value ?? []; } = [];
    [JsonIgnore] public bool IsFolder => Items.Length != 0;
    [JsonIgnore] public bool IsEnabled => IsFolder || CanNavigate;
    [JsonIgnore] public bool CanCloseTab => Target != nameof(Windows.Welcome);
    private bool _expanded, _searchExpanded, _visible = true;
    [JsonIgnore] public bool ShowChildren => IsFolder && (_expanded || _searchExpanded);
    [JsonIgnore] public bool Visible => _visible;

    internal void Toggle(bool open) {
        _expanded = open;
        _searchExpanded = false;
        OnPropertyChanged(nameof(ShowChildren));
    }

    internal bool Filter(string query, bool includeSubtree) {
        var matches = includeSubtree || Caption.Text.Contains(query, StringComparison.OrdinalIgnoreCase);
        var childMatches = false;
        foreach (var child in Items) childMatches |= child.Filter(query, matches);
        SetProperty(ref _searchExpanded, query.Length > 0 && childMatches, nameof(ShowChildren));
        SetProperty(ref _visible, Allowed && (IsFolder ? childMatches : matches), nameof(Visible));
        return Visible;
    }
    public string? ServiceKey { get; init; }
    [JsonIgnore] public Geometry? Icon { get; internal set; }
    [JsonIgnore] public bool CanNavigate { get; internal set; }
    private bool _isCurrent;
    [JsonIgnore] public bool IsCurrent { get => _isCurrent; internal set => SetProperty(ref _isCurrent, value); }
}

public sealed class RouteGroup(string title, Route[] items) : ObservableObject {
    [JsonIgnore] public string IconPath => FoundationModule.GroupIconPath(Title);
    [JsonIgnore] public IRelayCommand ToggleCommand => field ??= new RelayCommand(() => IsExpanded = !IsExpanded);
    public string Title { get; } = title;
    public Dictionary<string,string>? Titles { get; init; }
    [JsonIgnore] public PageCaption Caption => field ??= PageCaption.ForNavigation(Title, Titles);
    public Route[] Items { get; } = items;
    private bool _expanded = true;
    private bool? _searchExpanded;

    [JsonIgnore] public bool IsExpanded {
        get => _searchExpanded ?? _expanded;
        set {
            if (_searchExpanded.HasValue) _searchExpanded = value;
            else _expanded = value;
            OnPropertyChanged();
        }
    }

    internal void Filter(string query) {
        var matches = Caption.Text.Contains(query, StringComparison.OrdinalIgnoreCase);
        foreach (var item in Items) item.Filter(query, matches);
        _searchExpanded = query.Length > 0 ? true : null;
        OnPropertyChanged(nameof(IsExpanded));
    }
}
public sealed record SidebarConfig(string Brand, RouteGroup[] Groups) {
    public Dictionary<string, string>? BrandTitles { get; init; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SidebarConfig))]
internal partial class RouteJsonContext : JsonSerializerContext { }