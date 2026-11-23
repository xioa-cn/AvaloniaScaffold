using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.Authorization.AutoGen;
using Scaffold.Authorization.AuthorizationMapper.Repositories;
using Scaffold.Authorization.AuthorizationMapper.Services;
using Scaffold.Authorization.Utils;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.Models;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class BtnAuthViewModel : ViewModelBase, INavigationAware {
    private readonly IAuthorizationGradeService _grades;
    private readonly IButtonPermissionRepository _permissions;
    private IReadOnlyDictionary<string, string[]> _catalog = new Dictionary<string, string[]>();
    private int _revision;
    private readonly Dictionary<(string Route, string Control), ButtonPermissionChange> _pending = [];
    public bool HasPending => _pending.Count != 0;
    public string SaveCaption => HasPending ? string.Format(LangSource.Instance.ButtonAccess_SaveCount, _pending.Count) : LangSource.Instance.SettingsAccess_Save;
    private void NotifyPending() {
        OnPropertyChanged(nameof(HasPending));
        OnPropertyChanged(nameof(SaveCaption));
    }

    [ScaffoldConstructor(ServiceKeyed = nameof(BtnAuthViewModel), ServiceLifetime = ServiceLifetime.Transient)]
    public BtnAuthViewModel(IAuthorizationGradeService grades, IButtonPermissionRepository permissions) =>
        (_grades, _permissions) = (grades, permissions);

    [ObservableProperty] public partial string[] Pages { get; set; } = [];
    [ObservableProperty] public partial string? Page { get; set; }
    [ObservableProperty] public partial string[] Controls { get; set; } = [];
    [ObservableProperty] public partial string? ControlName { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(AllowedGrades)), NotifyPropertyChangedFor(nameof(AccessHint))] public partial MenuGrade[] Grades { get; set; } = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(AllowedGrades)), NotifyPropertyChangedFor(nameof(AccessHint))] public partial bool Restricted { get; set; }
    public IEnumerable<MenuGrade> AllowedGrades => Restricted ? Grades.Where(grade => grade.Selected) : [];
    public string? AccessHint => !Restricted ? LangSource.Instance.RouteEditor_Unrestricted : Grades.Any(grade => grade.Selected) ? null : LangSource.Instance.RouteEditor_NoLevels;

    internal void ApplyAccess(bool restricted, MenuGrade[] grades) {
        if (!Ready || Saving || Page is not { } route || ControlName is not { } name) return;
        Restricted = restricted;
        Grades = grades;
        _pending[(route, name)] = new(route, name, restricted ? grades.Where(grade => grade.Selected).Select(grade => grade.Level).ToArray() : null);
        NotifyPending();
        Status = LangSource.Instance.ButtonAccess_Draft;
    }
    [ObservableProperty] public partial bool Ready { get; set; }
    [ObservableProperty] public partial bool Saving { get; set; }
    [ObservableProperty] public partial string Status { get; set; } = "";

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedTo(NavigationContext context) {
        _catalog = ButtonPermissionCatalog.Snapshot();
        Pages = _catalog.Keys.ToArray();
        Page = Pages.FirstOrDefault();
        if (Page == null) Status = LangSource.Instance.ButtonAccess_NoPages;
    }
    public void OnNavigatedFrom(NavigationContext context) => Page = null;

    partial void OnPageChanged(string? value) {
        ControlName = null;
        Controls = value != null && _catalog.TryGetValue(value, out var names) ? names : [];
        ControlName = Controls.FirstOrDefault();
        if (ControlName == null) Status = LangSource.Instance.ButtonAccess_NoControls;
    }
    partial void OnControlNameChanged(string? value) => _ = LoadRuleAsync(Page, value);

    private async Task LoadRuleAsync(string? route, string? name) {
        var revision = ++_revision;
        Ready = Restricted = false;
        Grades = [];
        if (route == null || name == null) return;
        try {
            var grades = await _grades.ListGradesAsync();
            if (revision != _revision) return;
            var levels = _pending.TryGetValue((route, name), out var draft) ? draft.Levels : await _permissions.GetAllowedLevelsAsync(route, name);
            if (revision != _revision) return;
            Restricted = levels != null;
            Grades = grades.Select(grade => new MenuGrade(grade.Level, grade.Name, levels?.Contains(grade.Level) == true)).ToArray();
            Status = LangSource.Instance.ButtonAccess_SaveHint;
            Ready = true;
        } catch (Exception error) { if (revision == _revision) Status = error.Message; }
    }

    [RelayCommand]
    private async Task SaveAsync() {
        if (!HasPending || Saving) return;
        var changes = _pending.Values.ToArray();
        Saving = true;
        try {
            var grades = await _grades.ListGradesAsync();
            if (!Online.Shared.IsSuperuser && (Online.Shared.User is not { } user || grades.Count == 0 || user.Level != grades.Min(grade => grade.Level)))
                throw new UnauthorizedAccessException(LangSource.Instance.ButtonAccess_Denied);
            var validLevels = grades.Select(grade => grade.Level).ToHashSet();
            foreach (var change in changes)
                if (change.Levels?.Any(level => !validLevels.Contains(level)) == true)
                    throw new InvalidOperationException(string.Format(LangSource.Instance.ButtonAccess_Stale, change.Route, change.Control));
            await _permissions.SaveBatchAsync(changes);
            _pending.Clear();
            NotifyPending();
            Status = string.Format(LangSource.Instance.ButtonAccess_Saved, changes.Length);
        } catch (Exception error) { Status = error.Message; }
        finally { Saving = false; }
    }
}
