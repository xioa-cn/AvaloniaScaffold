using System.Text.Json.Nodes;

namespace Scaffold.Foundation.Views.Models;

internal sealed record SettingPage(string Target, string ServiceKey, PageCaption Caption) {
    internal static readonly SettingPage[] All = [
        new(nameof(Windows.LoggerSettingsPage), nameof(Windows.LoggerSettingsPage), PageCaption.Bind(nameof(LangSource.SettingsRoutes_LoggerSettingsPage), lang => lang.SettingsRoutes_LoggerSettingsPage)),
        new(nameof(Windows.ModulePage), nameof(Windows.ModulePage), PageCaption.Bind(nameof(LangSource.ModuleEditor_Title), lang => lang.ModuleEditor_Title)),
        new("SettingsAuthPage", "SettingsAuthPage", PageCaption.Bind(nameof(LangSource.SettingsRoutes_SettingsAuthPage), lang => lang.SettingsRoutes_SettingsAuthPage)),
        new("UserPage", "UserPage", PageCaption.Bind(nameof(LangSource.MainPage_Navigation_Users), lang => lang.MainPage_Navigation_Users)),
        new("RoutePage", "RoutePage", PageCaption.Bind(nameof(LangSource.MainPage_Navigation_Routes), lang => lang.MainPage_Navigation_Routes)),
        new("AuthPage", "AuthPage", PageCaption.Bind(nameof(LangSource.MainPage_Navigation_Auth), lang => lang.MainPage_Navigation_Auth)),
        new("BtnAuthPage", "BtnAuthPage", PageCaption.Bind(nameof(LangSource.SettingsRoutes_BtnAuthPage), lang => lang.SettingsRoutes_BtnAuthPage)),
        new("Themes", "ThemesSettings", PageCaption.Bind(nameof(LangSource.MainPage_Navigation_Themes), lang => lang.MainPage_Navigation_Themes))
    ];

    internal JsonObject? Rule(JsonArray? settings) => settings?.OfType<JsonObject>().SingleOrDefault(item => (string?)item["target"] == Target);
    internal Route ToRoute(JsonArray? settings) => new() {
        Target = Target, ServiceKey = ServiceKey, Module = "Common", Title = Target, FixedCaption = Caption,
        AllowedLevels = Rule(settings)?["allowedLevels"]?.AsArray().Select(level => level!.GetValue<int>()).ToArray()
    };
}
