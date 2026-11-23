using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using Scaffold.Authorization.AuthorizationMapper.Mapper;

namespace Scaffold.Foundation.Views.Models;

public sealed partial class MenuTranslation(string language, string text) : ObservableObject {
    public string Language { get; } = language;
    public string DisplayLanguage { get; } = GetDisplayLanguage(language);
    private static string GetDisplayLanguage(string key) {
        try { return System.Globalization.CultureInfo.GetCultureInfo(key.Replace('_', '-')).NativeName; }
        catch (System.Globalization.CultureNotFoundException) { return key; }
    }
    [ObservableProperty] public partial string Text { get; set; } = text;
}

public sealed partial class MenuGrade(int level, string name, bool selected) : ObservableObject {
    internal MenuGrade Copy() => new(Level, name, Selected);
    public int Level { get; } = level;
    public string Name { get; } = name;
    public string Label { get; } = $"{name} · {level}";
    [ObservableProperty] public partial bool Selected { get; set; } = selected;
}

public sealed partial class NavigationDraft : ObservableObject {
    private readonly JsonObject _source;
    public NavigationDraft? Parent { get; internal set; }
    public List<NavigationDraft> Children { get; } = [];
    public bool Container { get; }
    public bool IsPage => !Container;
    public string Target => (string?)_source["target"] ?? "";
    public string Label => new string('　', Depth) + (Container ? "▸ " : "· ") + Title;
    private int Depth => Parent == null ? 0 : Parent.Depth + 1;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Label))] public partial string Title { get; set; }
    [ObservableProperty] public partial bool Restricted { get; set; }
    public MenuTranslation[] Translations { get; }
    public MenuGrade[] Grades { get; }
    public IEnumerable<MenuGrade> AllowedGrades => Restricted ? Grades.Where(grade => grade.Selected) : [];
    public string? AccessHint => !Restricted ? LangSource.Instance.RouteEditor_Unrestricted : Grades.Any(grade => grade.Selected) ? null : LangSource.Instance.RouteEditor_NoLevels;

    internal void ApplyAccess(bool restricted, MenuGrade[] choices) {
        var levels = choices.Where(grade => grade.Selected).Select(grade => grade.Level).ToHashSet();
        foreach (var grade in Grades) grade.Selected = levels.Contains(grade.Level);
        Restricted = restricted;
        OnPropertyChanged(nameof(AllowedGrades));
        OnPropertyChanged(nameof(AccessHint));
    }

    public PageCaption? FixedCaption { get; }
    internal NavigationDraft(JsonObject source, NavigationDraft? parent, IReadOnlyList<AuthorizationGrade> grades, PageCaption? fixedCaption = null) {
        _source = source;
        Parent = parent;
        FixedCaption = fixedCaption;
        Title = fixedCaption?.Text ?? (string?)source["title"] ?? throw new InvalidDataException(LangSource.Instance.RouteEditor_MissingName);
        Container = parent == null || source["items"] is JsonArray { Count: > 0 } || source["target"] == null;
        var titles = source["titles"]?.AsObject() ?? new JsonObject();
        Translations = LangSource.SupportedLanguages
            .Select(key => new MenuTranslation(key, (string?)titles[key] ?? "")).ToArray();
        var levels = source["allowedLevels"]?.AsArray().Select(node => node!.GetValue<int>()).ToHashSet();
        Restricted = levels != null;
        Grades = grades.Select(grade => grade.Level).Union(levels ?? []).Order()
            .Select(level => new MenuGrade(level, grades.FirstOrDefault(grade => grade.Level == level)?.Name ?? LangSource.Instance.RouteEditor_UnknownLevel, levels?.Contains(level) == true)).ToArray();
        if (source["items"] is JsonArray items)
            Children.AddRange(items.Select(node => new NavigationDraft(node!.AsObject(), this, grades)));
    }

    internal JsonObject Export() {
        if (string.IsNullOrWhiteSpace(Title)) throw new InvalidDataException(LangSource.Instance.RouteEditor_NameRequired);
        if (Container && Parent != null && Children.Count == 0) throw new InvalidDataException(string.Format(LangSource.Instance.RouteEditor_FolderEmpty, Title));
        var result = _source.DeepClone().AsObject();
        result["title"] = Title.Trim();
        var titles = result["titles"]?.AsObject() ?? new JsonObject();
        foreach (var row in Translations) {
            if (string.IsNullOrWhiteSpace(row.Text)) titles.Remove(row.Language);
            else titles[row.Language] = row.Text.Trim();
        }
        if (titles.Count == 0) result.Remove("titles"); else if (titles.Parent == null) result["titles"] = titles;
        if (Container) result["items"] = new JsonArray(Children.Select(child => (JsonNode)child.Export()).ToArray());
        if (IsPage) {
            if (Restricted) result["allowedLevels"] = new JsonArray(Grades.Where(grade => grade.Selected).Select(grade => (JsonNode?)JsonValue.Create(grade.Level)).ToArray());
            else result.Remove("allowedLevels");
        }
        return result;
    }
}
