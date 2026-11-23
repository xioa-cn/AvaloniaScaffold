using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Authorization.AuthorizationMapper.Services;
using Scaffold.Authorization.Utils;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.Models;
using Scaffold.Mvvm.Module;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;
using Scaffold.Mvvm.Region;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class RouteViewModel : ViewModelBase, INavigationAware {
    [Inject, FromContainer] private readonly IRegionManager _regions;
    [Inject, FromContainer] private readonly UsingModuleKeys _keys;
    [Inject, FromContainer] private readonly ProjectModule _modules;

    [Inject, FromContainer(ScaffoldFoundationViewsCfg.Module)]
    private readonly IServiceScopeFactory _scopeFactory;

    private readonly List<NavigationDraft> _roots = [];
    private IReadOnlyList<AuthorizationGrade> _grades = [];
    private JsonArray? _original;
    private NavigationDraft? _moving;

    [InjectionConstructor]
    [ScaffoldConstructor(ServiceKeyed = nameof(RouteViewModel), ServiceLifetime = ServiceLifetime.Transient)]
    public partial RouteViewModel();

    [ObservableProperty] public partial NavigationDraft[] Rows { get; set; } = [];
    [ObservableProperty] public partial NavigationDraft? Selected { get; set; }
    [ObservableProperty] public partial PageRegistration[] Pages { get; set; } = [];
    [ObservableProperty] public partial PageRegistration? Page { get; set; }
    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial bool Ready { get; set; }

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedTo(NavigationContext context) => ReloadCommand.Execute(null);

    public void OnNavigatedFrom(NavigationContext context) {
    }

    [RelayCommand]
    private async Task ReloadAsync() {
        Ready = false;
        try {
            var active = _keys.Containers
                .Where(container => _modules.UsingModules?.ContainsKey(container.ModuleName) == true)
                .Select(container => container.ContainerName).ToHashSet();
            var document = SidebarFile.Read();
            var reserved = SidebarFile.SettingsTargets();
            Pages = _regions.GetRegisteredModuleRoutes().Where(page => active.Contains(page.Container) && !reserved.Contains(page.Target)).ToArray();
            Page = Pages.FirstOrDefault();
            _grades = await ReadGradesAsync();
            var groups = document["groups"]?.AsArray() ?? throw new InvalidDataException(LangSource.Instance.RouteEditor_MissingGroups);
            var editable = (JsonArray)groups.DeepClone();
            SidebarFile.ExcludeSettings(editable, reserved);
            var roots = editable.Select(node => new NavigationDraft(node!.AsObject(), null, _grades)).ToArray();
            _roots.Clear();
            _roots.AddRange(roots);
            _moving = null;
            _original = groups;
            Refresh(_roots.FirstOrDefault());
            Ready = true;
            Status = string.Format(LangSource.Instance.RouteEditor_Loaded, Pages.Length);
        }
        catch (Exception error) {
            Status = error.GetBaseException().Message;
        }
    }

    private static IEnumerable<NavigationDraft> Flatten(IEnumerable<NavigationDraft> nodes) {
        foreach (var node in nodes) {
            yield return node;
            foreach (var child in Flatten(node.Children)) yield return child;
        }
    }

    private void Refresh(NavigationDraft? selected) {
        Rows = Flatten(_roots).ToArray();
        Selected = selected;
    }

    private NavigationDraft? Destination => Selected?.Container == true ? Selected : Selected?.Parent;
    private List<NavigationDraft> Siblings(NavigationDraft node) => node.Parent?.Children ?? _roots;

    [RelayCommand]
    private void AddGroup() => Add(null, new JsonObject { ["title"] = LangSource.Instance.RouteEditor_NewGroup });

    [RelayCommand]
    private void AddFolder() {
        if (Destination is { } dest) Add(dest, new JsonObject { ["title"] = LangSource.Instance.RouteEditor_NewFolder });
        else Status = LangSource.Instance.RouteEditor_ChooseGroup;
    }

    [RelayCommand]
    private void AddPage() {
        if (Destination is not { } dest || Page is not { } page || !Pages.Contains(page)) {
            Status = LangSource.Instance.RouteEditor_ChoosePage;
            return;
        }

        Add(dest,
            new JsonObject {
                ["title"] = page.Target, ["module"] = page.Container, ["target"] = page.Target,
                ["serviceKey"] = page.ServiceKey
            });
    }

    private void Add(NavigationDraft? parent, JsonObject data) {
        var node = new NavigationDraft(data, parent, _grades);
        Siblings(node).Add(node);
        Refresh(node);
    }

    [RelayCommand]
    private void Remove() {
        if (Selected is not { } node) return;
        Siblings(node).Remove(node);
        _moving = null;
        Refresh(node.Parent ?? _roots.FirstOrDefault());
    }

    [RelayCommand]
    private void Up() => Move(-1);

    [RelayCommand]
    private void Down() => Move(1);

    private void Move(int offset) {
        if (Selected is not { } node) return;
        var siblings = Siblings(node);
        var index = siblings.IndexOf(node) + offset;
        if (index < 0 || index >= siblings.Count) return;
        siblings.Remove(node);
        siblings.Insert(index, node);
        Refresh(node);
    }

    [RelayCommand]
    private void PickUp() {
        if (Selected?.Parent == null) {
            Status = LangSource.Instance.RouteEditor_ChooseMove;
            return;
        }

        _moving = Selected;
        Status = string.Format(LangSource.Instance.RouteEditor_Picked, Selected.Title);
    }

    [RelayCommand]
    private void Place() {
        if (_moving is not { } node || Selected is not { Container: true } dest) {
            Status = LangSource.Instance.RouteEditor_ChooseDestination;
            return;
        }

        for (var ancestor = dest; ancestor != null; ancestor = ancestor.Parent)
            if (ancestor == node) {
                Status = LangSource.Instance.RouteEditor_Cycle;
                return;
            }

        Siblings(node).Remove(node);
        node.Parent = dest;
        dest.Children.Add(node);
        _moving = null;
        Refresh(node);
        Status = LangSource.Instance.RouteEditor_Moved;
    }

    private async Task<List<AuthorizationGrade>> ReadGradesAsync() {
        using var scope = _scopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IAuthorizationGradeService>().ListGradesAsync();
    }

    [RelayCommand]
    private async Task SaveAsync() {
        if (!Ready || _original == null) return;
        Ready = false;
        try {
            var grades = await ReadGradesAsync();
            if (!Online.Shared.IsSuperuser && (Online.Shared.User is not { } user || grades.Count == 0 ||
                user.Level != grades.Min(grade => grade.Level)))
                throw new UnauthorizedAccessException(LangSource.Instance.RouteEditor_SaveDenied);
            var groups = new JsonArray(_roots.Select(node => (JsonNode)node.Export()).ToArray());
            SidebarFile.Save(groups, _original);
            _original = groups;
            Status = LangSource.Instance.RouteEditor_Saved;
        }
        catch (Exception error) {
            Status = error.GetBaseException().Message;
        }
        finally {
            Ready = true;
        }
    }
}
