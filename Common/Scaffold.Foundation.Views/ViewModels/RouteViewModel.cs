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
            Pages = _regions.GetRegisteredModuleRoutes().Where(page => active.Contains(page.Container)).ToArray();
            Page = Pages.FirstOrDefault();
            _grades = await ReadGradesAsync();
            var groups = SidebarFile.Read()["groups"]?.AsArray() ?? throw new InvalidDataException("缺少 groups 配置。");
            var roots = groups.Select(node => new NavigationDraft(node!.AsObject(), null, _grades)).ToArray();
            _roots.Clear();
            _roots.AddRange(roots);
            _moving = null;
            _original = groups;
            Refresh(_roots.FirstOrDefault());
            Ready = true;
            Status = $"已发现 {Pages.Length} 个注册页面。更改在保存后生效。";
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
    private void AddGroup() => Add(null, new JsonObject { ["title"] = "新分组" });

    [RelayCommand]
    private void AddFolder() {
        if (Destination is { } dest) Add(dest, new JsonObject { ["title"] = "新目录" });
        else Status = "请先选择一个分组。";
    }

    [RelayCommand]
    private void AddPage() {
        if (Destination is not { } dest || Page is not { } page) {
            Status = "请选择分组和注册页面。";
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
            Status = "请选择要移动的目录或页面。";
            return;
        }

        _moving = Selected;
        Status = $"已选「{Selected.Title}」，请选择目标分组或目录，再点击「移入」。";
    }

    [RelayCommand]
    private void Place() {
        if (_moving is not { } node || Selected is not { Container: true } dest) {
            Status = "请选择要移动的项目及目标目录。";
            return;
        }

        for (var ancestor = dest; ancestor != null; ancestor = ancestor.Parent)
            if (ancestor == node) {
                Status = "不能移入自身或其子目录。";
                return;
            }

        Siblings(node).Remove(node);
        node.Parent = dest;
        dest.Children.Add(node);
        _moving = null;
        Refresh(node);
        Status = "已移动，保存后生效。";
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
            if (Online.Shared.User is not { } user || grades.Count == 0 ||
                user.Level != grades.Min(grade => grade.Level))
                throw new UnauthorizedAccessException("只有最高权限等级的已登录用户可以保存导航配置。");
            var groups = new JsonArray(_roots.Select(node => (JsonNode)node.Export()).ToArray());
            SidebarFile.Save(groups, _original);
            _original = groups;
            Status = "已保存，左侧导航已更新。";
        }
        catch (Exception error) {
            Status = error.GetBaseException().Message;
        }
        finally {
            Ready = true;
        }
    }
}