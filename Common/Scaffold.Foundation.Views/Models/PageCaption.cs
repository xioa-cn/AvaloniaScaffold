using CommunityToolkit.Mvvm.ComponentModel;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.Models;

public sealed class PageCaption : ObservableObject {
    private readonly Func<string> read;
    public string Text => read();

    private PageCaption(Func<string> read) => this.read = read;

    internal static PageCaption Bind(string key, Func<LangSource, string> select) {
        var source = LangSource.Instance;
        var caption = new PageCaption(() => select(source));
        source.PropertyChanged += (_, args) => {
            if (args.PropertyName == key) caption.OnPropertyChanged(nameof(Text));
        };
        return caption;
    }

    private static readonly Dictionary<string, PageCaption> Theme = new(StringComparer.Ordinal) {
        ["Violet"] = Bind(nameof(LangSource.ThemesSettings_Presets_Violet), lang => lang.ThemesSettings_Presets_Violet),
        ["Blue"] = Bind(nameof(LangSource.ThemesSettings_Presets_Blue), lang => lang.ThemesSettings_Presets_Blue),
        ["Teal"] = Bind(nameof(LangSource.ThemesSettings_Presets_Teal), lang => lang.ThemesSettings_Presets_Teal),
        ["Green"] = Bind(nameof(LangSource.ThemesSettings_Presets_Green), lang => lang.ThemesSettings_Presets_Green),
        ["Amber"] = Bind(nameof(LangSource.ThemesSettings_Presets_Amber), lang => lang.ThemesSettings_Presets_Amber),
        ["Orange"] = Bind(nameof(LangSource.ThemesSettings_Presets_Orange), lang => lang.ThemesSettings_Presets_Orange),
        ["Rose"] = Bind(nameof(LangSource.ThemesSettings_Presets_Rose), lang => lang.ThemesSettings_Presets_Rose),
        ["Slate"] = Bind(nameof(LangSource.ThemesSettings_Presets_Slate), lang => lang.ThemesSettings_Presets_Slate),
        ["Primary"] = Bind(nameof(LangSource.ThemesSettings_Roles_Primary), lang => lang.ThemesSettings_Roles_Primary),
        ["Secondary"] = Bind(nameof(LangSource.ThemesSettings_Roles_Secondary), lang => lang.ThemesSettings_Roles_Secondary),
        ["Tertiary"] = Bind(nameof(LangSource.ThemesSettings_Roles_Tertiary), lang => lang.ThemesSettings_Roles_Tertiary),
        ["PrimaryContainer"] = Bind(nameof(LangSource.ThemesSettings_Roles_PrimaryContainer), lang => lang.ThemesSettings_Roles_PrimaryContainer),
        ["Surface"] = Bind(nameof(LangSource.ThemesSettings_Roles_Surface), lang => lang.ThemesSettings_Roles_Surface),
        ["Error"] = Bind(nameof(LangSource.ThemesSettings_Roles_Error), lang => lang.ThemesSettings_Roles_Error),
    };

    public static PageCaption ForNavigation(string title, IReadOnlyDictionary<string, string>? titles = null) =>
        new(() => titles != null && titles.TryGetValue(LangManager.Instance.CurrentLanguage, out var value)
            && !string.IsNullOrWhiteSpace(value) ? value : title);
    internal void Refresh() => OnPropertyChanged(nameof(Text));
    public static PageCaption ForTheme(string key) => Theme.TryGetValue(key, out var caption)
        ? caption : new PageCaption(() => key);
}
