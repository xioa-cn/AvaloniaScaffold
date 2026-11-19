using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Scaffold.Foundation.Views.Models;

public sealed class Route : ObservableObject {
    public required string Title { get; init; }
    public required string Module { get; init; }
    public required string Target { get; init; }
    public string? ServiceKey { get; init; }
    [JsonIgnore] public object? Icon { get; internal set; }
    [JsonIgnore] public bool CanNavigate { get; internal set; }
    private bool _isCurrent;
    [JsonIgnore] public bool IsCurrent { get => _isCurrent; internal set => SetProperty(ref _isCurrent, value); }
}

public sealed record RouteGroup(string Title, Route[] Items);
public sealed record SidebarConfig(string Brand, RouteGroup[] Groups);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SidebarConfig))]
internal partial class RouteJsonContext : JsonSerializerContext { }