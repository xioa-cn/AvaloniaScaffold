using CommunityToolkit.Mvvm.ComponentModel;

namespace Scaffold.Foundation.Views.Models;

public sealed class PageCaption : ObservableObject {
    private readonly Func<string> read;
    public string Text => read();

    private PageCaption(Func<string> read) => this.read = read;

    private static PageCaption Bind(string key, Func<LangSource, string> select) {
        var source = LangSource.Instance;
        var caption = new PageCaption(() => select(source));
        source.PropertyChanged += (_, args) => {
            if (args.PropertyName == key) caption.OnPropertyChanged(nameof(Text));
        };
        return caption;
    }

    private static readonly Dictionary<string, PageCaption> Navigation = new(StringComparer.Ordinal) {
        ["Admin Portal"] = Bind(nameof(LangSource.MainPage_Navigation_Brand), lang => lang.MainPage_Navigation_Brand),
        ["工作台"] = Bind(nameof(LangSource.MainPage_Navigation_Workspace), lang => lang.MainPage_Navigation_Workspace),
        ["仪表盘"] = Bind(nameof(LangSource.MainPage_Navigation_Dashboard), lang => lang.MainPage_Navigation_Dashboard),
        ["客户管理"] = Bind(nameof(LangSource.MainPage_Navigation_Customers), lang => lang.MainPage_Navigation_Customers),
        ["订单中心"] = Bind(nameof(LangSource.MainPage_Navigation_Orders), lang => lang.MainPage_Navigation_Orders),
        ["合同管理"] = Bind(nameof(LangSource.MainPage_Navigation_Contracts), lang => lang.MainPage_Navigation_Contracts),
        ["发票管理"] = Bind(nameof(LangSource.MainPage_Navigation_Invoices), lang => lang.MainPage_Navigation_Invoices),
        ["财务管理"] = Bind(nameof(LangSource.MainPage_Navigation_Finance), lang => lang.MainPage_Navigation_Finance),
        ["财务报表"] = Bind(nameof(LangSource.MainPage_Navigation_Reports), lang => lang.MainPage_Navigation_Reports),
        ["系统设置"] = Bind(nameof(LangSource.MainPage_Navigation_System), lang => lang.MainPage_Navigation_System),
        ["用户管理"] = Bind(nameof(LangSource.MainPage_Navigation_Users), lang => lang.MainPage_Navigation_Users),
        ["路由管理"] = Bind(nameof(LangSource.MainPage_Navigation_Routes), lang => lang.MainPage_Navigation_Routes),
        ["权限管理"] = Bind(nameof(LangSource.MainPage_Navigation_Permissions), lang => lang.MainPage_Navigation_Permissions),
        ["团队权限"] = Bind(nameof(LangSource.MainPage_Navigation_Team), lang => lang.MainPage_Navigation_Team),
        ["权限"] = Bind(nameof(LangSource.MainPage_Navigation_Auth), lang => lang.MainPage_Navigation_Auth),
        ["主题设置"] = Bind(nameof(LangSource.MainPage_Navigation_Themes), lang => lang.MainPage_Navigation_Themes),
    };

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

    public static PageCaption ForNavigation(string title) => Navigation.TryGetValue(title, out var caption)
        ? caption : new PageCaption(() => title);
    public static PageCaption ForTheme(string key) => Theme.TryGetValue(key, out var caption)
        ? caption : new PageCaption(() => key);
}
