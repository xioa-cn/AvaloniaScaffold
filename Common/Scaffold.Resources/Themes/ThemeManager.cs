using Avalonia;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Scaffold.Resources.Themes;

public static class ThemeManager {
    public static void SetPalette(ThemePalette palette) => GetTheme().ApplyPalette(palette);

    public static ThemePalette CurrentPalette => GetTheme().Palette;

    public static Color CurrentSeedColor => GetTheme().SeedColor;

    public static DynamicPalette CurrentColors => GetTheme().Colors;
    public static void SetContrast(ContrastAdjustment adjustment) => GetTheme().ApplyContrast(adjustment);

    public static void SetSeedColor(Color seedColor) => GetTheme().ApplySeedColor(seedColor);

    public static void SetSeedColor(string seedColor) => SetSeedColor(Color.Parse(seedColor));

    public static void SetMode(ThemeVariant variant) {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentNullException.ThrowIfNull(variant);
        if (variant != ThemeVariant.Default && variant != ThemeVariant.Light && variant != ThemeVariant.Dark) {
            throw new ArgumentException("主题模式只支持 Default、Light 或 Dark。", nameof(variant));
        }

        GetApplication().RequestedThemeVariant = variant;
    }

    private static UrsaResources GetTheme() {
        Dispatcher.UIThread.VerifyAccess();
        return FindTheme(GetApplication().Styles)
               ?? throw new InvalidOperationException("请先在 Application.Styles 中加载 Themes/UrsaResources.axaml。");
    }

    private static Application GetApplication() =>
        Application.Current ?? throw new InvalidOperationException("请在 Avalonia Application 初始化后操作主题。");

    private static UrsaResources? FindTheme(IStyle style) {
        if (style is UrsaResources theme) {
            return theme;
        }

        if (style is StyleInclude include) {
            return FindTheme(include.Loaded);
        }

        if (style is Styles styles) {
            foreach (var child in styles) {
                if (FindTheme(child) is { } result) {
                    return result;
                }
            }
        }

        return null;
    }
}