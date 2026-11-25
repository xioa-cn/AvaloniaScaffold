using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Resources.Themes;

namespace Scaffold.Foundation.Views.Models;

public sealed record AppearancePreferences(string? ThemeMode, string? SeedColor, string? Language) {
    public ContrastAdjustment? Contrast { get; init; }
    public string? LayoutMode { get; init; }
    private static readonly string FilePath = Path.Combine(AppContext.BaseDirectory, "appearance.json");

    public static void Restore() {
        if (!File.Exists(FilePath)) return;
        try {
            var settings = JsonSerializer.Deserialize(File.ReadAllBytes(FilePath), AppearanceJsonContext.Default.AppearancePreferences);
            if (settings is null) return;
            if (Enum.TryParse<MainLayoutMode>(settings.LayoutMode, out var layout)) MainLayoutPreference.Current.SetMode(layout);
            var mode = settings.ThemeMode switch {
                "Default" => ThemeVariant.Default, "Light" => ThemeVariant.Light, "Dark" => ThemeVariant.Dark, _ => null
            };
            if (mode is not null) ThemeManager.SetMode(mode);
            if (settings.SeedColor is { Length: 7 } hex && hex[0] == '#' && Color.TryParse(hex, out var color))
                ThemeManager.SetSeedColor(color);
            if (settings.Contrast is { } contrast) ThemeManager.SetContrast(contrast);
            if (settings.Language is { } language && LangSource.SupportedLanguages.Contains(language, StringComparer.OrdinalIgnoreCase))
                LangManager.Instance.ChangeLang(language);
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) {
            Trace.TraceWarning($"读取外观设置失败 ({FilePath}): {ex.Message}");
        }
    }

    internal static void Save() {
        var variant = Application.Current?.RequestedThemeVariant;
        var mode = variant == ThemeVariant.Dark ? "Dark" : variant == ThemeVariant.Light ? "Light" : "Default";
        var seed = ThemeManager.CurrentSeedColor;
        var settings = new AppearancePreferences(mode, $"#{seed.R:X2}{seed.G:X2}{seed.B:X2}", LangManager.Instance.CurrentLanguage) { Contrast = ThemeManager.CurrentColors.Adjustment, LayoutMode = MainLayoutPreference.Current.Mode.ToString() };
        var temp = $"{FilePath}.{Guid.NewGuid():N}.tmp";
        try {
            try {
                File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(settings, AppearanceJsonContext.Default.AppearancePreferences));
                File.Move(temp, FilePath, overwrite: true);
            } finally {
                if (File.Exists(temp)) File.Delete(temp);
            }
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            Trace.TraceWarning($"保存外观设置失败 ({FilePath}): {ex.Message}");
        }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AppearancePreferences))]
internal partial class AppearanceJsonContext : JsonSerializerContext;
