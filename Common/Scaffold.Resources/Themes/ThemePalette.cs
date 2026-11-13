using Avalonia.Media;

namespace Scaffold.Resources.Themes;

public enum ThemePalette {
    Violet,
    Blue,
    Teal,
    Green,
    Amber,
    Orange,
    Rose,
    Slate,
    Custom
}

public sealed record ThemePaletteInfo(
    ThemePalette Palette,
    string Name,
    Color SeedColor,
    Color Primary,
    Color Secondary,
    Color Tertiary);

public static class ThemePalettes {
    public static IReadOnlyList<ThemePaletteInfo> All { get; } = Array.AsReadOnly(new[] {
        Create(ThemePalette.Violet, "鸢尾紫", "#6750A4"),
        Create(ThemePalette.Blue, "晴空蓝", "#355CA8"),
        Create(ThemePalette.Teal, "青碧", "#006A60"),
        Create(ThemePalette.Green, "森林绿", "#386A20"),
        Create(ThemePalette.Amber, "琥珀金", "#795900"),
        Create(ThemePalette.Orange, "暖橘", "#914C00"),
        Create(ThemePalette.Rose, "玫瑰红", "#984061"),
        Create(ThemePalette.Slate, "岩灰", "#526070")
    });

    public static ThemePaletteInfo Get(ThemePalette palette) =>
        All.FirstOrDefault(item => item.Palette == palette)
        ?? throw new ArgumentOutOfRangeException(nameof(palette), palette, "未知主题配色。");

    private static ThemePaletteInfo Create(ThemePalette palette, string name, string seed) {
        var colors = DynamicPalette.Create(Color.Parse(seed));
        return new ThemePaletteInfo(palette, name, colors.SeedColor, colors.Light["Primary"],
            colors.Light["Secondary"], colors.Light["Tertiary"]);
    }
}