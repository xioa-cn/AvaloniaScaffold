using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Scaffold.Foundation.Views.Models;

public sealed class Route : ObservableObject {
    public required string Title { get; init; }
    public string? Target { get; init; }
    public string Icon { get; init; } = "M2,3 H14 V13 H2 Z M3,5 V12 H13 V5 Z";
    [JsonIgnore] public bool CanNavigate => !string.IsNullOrWhiteSpace(Target);
    private bool _isCurrent;
    [JsonIgnore] public bool IsCurrent { get => _isCurrent; internal set => SetProperty(ref _isCurrent, value); }
}

public sealed record RouteGroup(string Title, Route[] Items);
public sealed record SidebarConfig(string Brand, RouteGroup[] Groups);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SidebarConfig))]
internal partial class RouteJsonContext : JsonSerializerContext { }