using Microsoft.Extensions.DependencyInjection;
using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Scaffold.Authorization.AuthorizationMapper.Services;
using Scaffold.Authorization.Utils;
using Scaffold.Foundation.Views.Models;
using Scaffold.Mvvm.Mvvm;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class SettingsAuthViewModel : ViewModelBase, ITabEditState {
    private readonly IAuthorizationGradeService _grades;
    private JsonArray? _original;
    private readonly Dictionary<NavigationDraft, SettingPage> _pages = [];
    private readonly HashSet<NavigationDraft> _changed = [];
    private int _revision;
    [ObservableProperty] public partial NavigationDraft[] Rows { get; set; } = [];
    [ObservableProperty] public partial NavigationDraft? Selected { get; set; }
    [ObservableProperty] public partial bool HasChanges { get; set; }
    [ObservableProperty] public partial string Status { get; set; } = "";
    [ScaffoldConstructor(ServiceKeyed = nameof(SettingsAuthViewModel), ServiceLifetime = ServiceLifetime.Transient)]
    public SettingsAuthViewModel(IAuthorizationGradeService grades) => _grades = grades;

    internal void Clear() {
        _revision++;
        Selected = null;
        Rows = [];
        _pages.Clear();
        _changed.Clear();
        _original = null;
        HasChanges = false;
        Status = "";
    }

    internal async Task LoadAsync() {
        Clear();
        if (!Online.Shared.IsSuperuser) return;
        var revision = _revision;
        try {
            var grades = await _grades.ListGradesAsync();
            if (revision != _revision || !Online.Shared.IsSuperuser) return;
            var settings = SidebarFile.Read()["settings"]?.AsArray() ?? [];
            foreach (var page in SettingPage.All) {
                if (Route.IsSuperuserOnly(page.Target)) continue;
                var rule = new JsonObject { ["target"] = page.Target, ["allowedLevels"] = page.Rule(settings)?["allowedLevels"]?.DeepClone() };
                _pages.Add(new NavigationDraft(rule, null, grades, page.Caption), page);
            }
            Rows = _pages.Keys.ToArray();
            Selected = Rows.FirstOrDefault();
            _original = settings;
        } catch (Exception error) { if (revision == _revision) Status = error.Message; }
    }

    internal void Apply(NavigationDraft row, bool restricted, MenuGrade[] grades) {
        if (!Online.Shared.IsSuperuser || !_pages.ContainsKey(row)) return;
        row.ApplyAccess(restricted, grades);
        _changed.Add(row);
        HasChanges = true;
        Status = string.Format(LangSource.Instance.ButtonAccess_SettingsPending, _changed.Count);
    }

    [RelayCommand]
    private void Save() {
        if (!Online.Shared.IsSuperuser || _original == null || !HasChanges) return;
        try {
            var settings = _original.DeepClone().AsArray();
            foreach (var row in _changed) {
                var item = _pages[row].Rule(settings);
                if (item == null) settings.Add(item = new JsonObject { ["target"] = row.Target });
                if (row.Restricted) item["allowedLevels"] = new JsonArray(row.AllowedGrades.Select(grade => (JsonNode?)JsonValue.Create(grade.Level)).ToArray());
                else item.Remove("allowedLevels");
            }
            SidebarFile.SaveSettings(_original, settings);
            _original = settings;
            _changed.Clear();
            HasChanges = false;
            Status = LangSource.Instance.ButtonAccess_SettingsSaved;
        } catch (Exception error) { Status = error.Message; }
    }
}
