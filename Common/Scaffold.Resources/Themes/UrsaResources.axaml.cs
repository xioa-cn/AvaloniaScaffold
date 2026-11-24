using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Scaffold.Resources.Themes;

public partial class UrsaResources : Styles {
    private ThemePalette _palette = ThemePalette.Violet;
    private DynamicPalette _colors;

    public UrsaResources() {
        AvaloniaXamlLoader.Load(this);
        _colors = DynamicPalette.Create(Color.Parse("#6750A4"));
        ApplyColors(_colors);
    }

    public ThemePalette Palette {
        get => _palette;
        set => ApplyPalette(value);
    }

    public Color SeedColor {
        get => _colors.SeedColor;
        set => ApplySeedColor(value);
    }

    public DynamicPalette Colors => _colors;

    public void ApplyPalette(ThemePalette palette) {
        Dispatcher.UIThread.VerifyAccess();
        var definition = ThemePalettes.Get(palette);
        ApplyColors(DynamicPalette.Create(definition.SeedColor, _colors.Adjustment));
        _palette = palette;
    }

    public void ApplySeedColor(Color seedColor) {
        Dispatcher.UIThread.VerifyAccess();
        ApplyColors(DynamicPalette.Create(seedColor, _colors.Adjustment));
        _palette = ThemePalette.Custom;
    }

    public void ApplyContrast(ContrastAdjustment adjustment) {
        Dispatcher.UIThread.VerifyAccess();
        ApplyColors(DynamicPalette.Create(SeedColor, adjustment));
    }

    private void ApplyColors(DynamicPalette colors) {
        ApplyVariant(colors, ThemeVariant.Light, false);
        ApplyVariant(colors, ThemeVariant.Dark, true);
        _colors = colors;
    }

    private void ApplyVariant(DynamicPalette palette, ThemeVariant variant, bool dark) {
        var scheme = dark ? palette.Dark : palette.Light;
        ApplyAccent(ThemeColorFamily.Primary, palette, variant, dark);
        ApplyAccent(ThemeColorFamily.Secondary, palette, variant, dark);
        ApplyAccent(ThemeColorFamily.Tertiary, palette, variant, dark);
        SetSemiBrush("SemiColorFocusBorder", scheme["Primary"], variant);
        SetSemiBrush("SemiColorLink", scheme["Primary"], variant);
        SetSemiBrush("SemiColorLinkPointerover", palette.GetTone(ThemeColorFamily.Primary, dark ? 85 : 35), variant);
        SetSemiBrush("SemiColorLinkActive", palette.GetTone(ThemeColorFamily.Primary, dark ? 90 : 30), variant);
        SetSemiBrush("SemiColorLinkVisited", scheme["Tertiary"], variant);
        SetSemiBrush("SemiColorNavBackground", scheme["SurfaceContainerLow"], variant);

        var backgroundRoles = new[]
            { "Surface", "SurfaceContainerLow", "SurfaceContainer", "SurfaceContainerHigh", "SurfaceContainerHighest" };
        for (var level = 0; level < backgroundRoles.Length; level++) {
            SetSemiBrush($"SemiColorBackground{level}", scheme[backgroundRoles[level]], variant);
        }

        for (var level = 0; level <= 3; level++) {
            SetSemiBrush($"SemiColorText{level}", scheme["OnSurface"], variant);
        }

        for (var level = 0; level <= 2; level++) {
            SetSemiBrush($"SemiColorFill{level}", scheme["OnSurface"], variant);
        }

        SetSemiBrush("SemiColorBorder", scheme["OnSurface"], variant);
        SetSemiBrush("SemiColorDisabledText", scheme["OnSurface"], variant);
        SetSemiBrush("SemiColorDisabledFill", scheme["OnSurface"], variant);
        SetSemiBrush("SemiColorDisabledBorder", scheme["SurfaceContainerHighest"], variant);
        SetSemiBrush("SemiColorDisabledBackground", scheme["SurfaceContainerHighest"], variant);

        if (!Resources.ThemeDictionaries.TryGetValue(variant, out var existing) ||
            existing is not ResourceDictionary tokens) {
            tokens = new ResourceDictionary();
            Resources.ThemeDictionaries[variant] = tokens;
        }

        foreach (var entry in scheme) {
            SetToken(tokens, entry.Key, entry.Value);
        }

        if (dark) {
            tokens["ButtonDefaultPrimaryForeground"] = tokens["ScaffoldPrimaryBrush"];
            tokens["ButtonDefaultSecondaryForeground"] = tokens["ScaffoldSecondaryBrush"];
        }

        SetToken(tokens, "Seed", palette.SeedColor);
        SetToken(tokens, "NavLogoEdgeCore", dark ? palette.GetTone(ThemeColorFamily.Primary, 95) : scheme["OnPrimary"]);
        SetToken(tokens, "NavLogoSheen", dark ? palette.GetTone(ThemeColorFamily.Primary, 85) : scheme["PrimaryContainer"]);
        SetToken(tokens, "NavLogoFold", dark ? palette.GetTone(ThemeColorFamily.Primary, 35) : scheme["OnPrimaryContainer"]);
        SetToken(tokens, "NavLogoInk", dark ? palette.GetTone(ThemeColorFamily.Primary, 55) : scheme["OnPrimaryContainer"]);
    }

    private void ApplyAccent(ThemeColorFamily family, DynamicPalette palette, ThemeVariant variant, bool dark) {
        var name = family.ToString();
        SetSemiBrush($"SemiColor{name}", (dark ? palette.Dark : palette.Light)[name + "Solid"], variant);
        SetSemiBrush($"SemiColor{name}Pointerover", palette.GetTone(family, 35), variant);
        SetSemiBrush($"SemiColor{name}Active", palette.GetTone(family, 30), variant);
        if (family != ThemeColorFamily.Tertiary) {
            SetSemiBrush($"SemiColor{name}Disabled", palette.GetTone(family, dark ? 30 : 80), variant);
        }

        SetSemiBrush($"SemiColor{name}Light", palette.GetTone(family, dark ? 20 : 95), variant);
        SetSemiBrush($"SemiColor{name}LightPointerover", palette.GetTone(family, dark ? 25 : 90), variant);
        SetSemiBrush($"SemiColor{name}LightActive", palette.GetTone(family, dark ? 30 : 85), variant);
    }

    private void SetSemiBrush(string key, Color color, ThemeVariant variant) {
        if (!TryGetResource(key, variant, out var resource) || resource is not SolidColorBrush brush) {
            throw new InvalidOperationException($"Semi 主题资源 '{key}' ({variant}) 不存在或不是可变画刷，请检查组件库版本。");
        }

        brush.Color = color;
    }

    private static void SetToken(ResourceDictionary tokens, string name, Color color) {
        var colorKey = $"Scaffold{name}Color";
        if (!tokens.TryGetValue(colorKey, out var previous) || previous is not Color previousColor || previousColor != color) {
            tokens[colorKey] = color;
        }
        var key = $"Scaffold{name}Brush";
        if (tokens.TryGetValue(key, out var existing) && existing is SolidColorBrush brush) {
            brush.Color = color;
        }
        else {
            tokens[key] = new SolidColorBrush(color);
        }
    }
}