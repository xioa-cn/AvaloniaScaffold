using System.Collections.ObjectModel;
using Avalonia.Media;
using MaterialColorUtilities.ColorAppearance;
using MaterialColorUtilities.Palettes;

namespace Scaffold.Resources.Themes;

public enum ThemeColorFamily {
    Primary,
    Secondary,
    Tertiary,
    Neutral,
    NeutralVariant,
    Error
}

public sealed class DynamicPalette {
    private readonly IReadOnlyDictionary<ThemeColorFamily, TonalPalette> _families;
    private readonly Dictionary<(ThemeColorFamily Family, int Tone), Color> _tones = new();
    private readonly object _syncRoot = new();
    private static readonly TonalPalette Gray = TonalPalette.FromHueAndChroma(0, 0);

    public ContrastAdjustment Adjustment { get; }
    private DynamicPalette(Color seedColor, ContrastAdjustment adjustment) {
        Adjustment = adjustment.Normalize();
        SeedColor = seedColor;
        var seed = Hct.FromInt(seedColor.ToUInt32());
        _families = new Dictionary<ThemeColorFamily, TonalPalette> {
            [ThemeColorFamily.Primary] = TonalPalette.FromHueAndChroma(seed.Hue, 36),
            [ThemeColorFamily.Secondary] = TonalPalette.FromHueAndChroma(seed.Hue, 16),
            [ThemeColorFamily.Tertiary] = TonalPalette.FromHueAndChroma((seed.Hue + 60) % 360, 24),
            [ThemeColorFamily.Neutral] = Gray,
            [ThemeColorFamily.NeutralVariant] = Gray,
            [ThemeColorFamily.Error] = TonalPalette.FromHueAndChroma(25, 84)
        };
        Light = CreateScheme(false);
        Dark = CreateScheme(true);
    }

    public Color SeedColor { get; }
    public IReadOnlyDictionary<string, Color> Light { get; }
    public IReadOnlyDictionary<string, Color> Dark { get; }

    public static DynamicPalette Create(Color seedColor, ContrastAdjustment? adjustment = null) {
        if (seedColor.A != byte.MaxValue) {
            throw new ArgumentException("种子色必须是不透明颜色，请使用 #RRGGBB 或 #FFRRGGBB。", nameof(seedColor));
        }

        return new DynamicPalette(seedColor, adjustment ?? new());
    }

    public Color GetTone(ThemeColorFamily family, int tone) {
        if (tone is < 0 or > 100) {
            throw new ArgumentOutOfRangeException(nameof(tone), "HCT 色调必须在 0 到 100 之间。");
        }

        if (!_families.TryGetValue(family, out var palette)) {
            throw new ArgumentOutOfRangeException(nameof(family));
        }

        lock (_syncRoot) {
            var key = (family, tone);
            if (!_tones.TryGetValue(key, out var color)) {
                color = Color.FromUInt32(palette[(uint)tone]);
                _tones.Add(key, color);
            }
            return color;
        }
    }

    private IReadOnlyDictionary<string, Color> CreateScheme(bool dark) {
        var colors = new Dictionary<string, Color>(StringComparer.Ordinal);
        foreach (var family in new[] {
                     ThemeColorFamily.Primary, ThemeColorFamily.Secondary, ThemeColorFamily.Tertiary,
                     ThemeColorFamily.Error
                 }) {
            var name = family.ToString();
            colors[name] = GetTone(family, dark ? 80 : 40);
            colors["On" + name] = GetTone(family, dark ? 20 : 100);
            colors[name + "Container"] = GetTone(family, dark ? 30 : 90);
            colors["On" + name + "Container"] = GetTone(family, dark ? 90 : 10);
            colors[name + "Solid"] = GetTone(family, 40);
            colors["On" + name + "Solid"] = GetTone(family, 100);
        }

        var primaryText = ContrastAdjustment.Measure(SeedColor, Colors.Black) > ContrastAdjustment.Measure(SeedColor, Colors.White)
            ? Colors.Black : Colors.White;
        colors["Primary"] = colors["PrimarySolid"] = SeedColor;
        colors["OnPrimary"] = colors["OnPrimarySolid"] = primaryText;

        static Color GrayLevel(byte level) => Color.FromRgb(level, level, level);

        colors["Background"] = dark ? GrayLevel(0x1E) : Colors.White;
        colors["OnBackground"] = dark ? GrayLevel(0xD4) : GetTone(ThemeColorFamily.Neutral, 10);
        colors["Surface"] = colors["Background"];
        colors["OnSurface"] = colors["OnBackground"];
        colors["SurfaceVariant"] = GetTone(ThemeColorFamily.NeutralVariant, dark ? 30 : 90);
        colors["OnSurfaceVariant"] = GetTone(ThemeColorFamily.NeutralVariant, dark ? 80 : 30);
        colors["SurfaceDim"] = dark ? GrayLevel(0x1B) : GetTone(ThemeColorFamily.Neutral, 87);
        colors["SurfaceBright"] = dark ? GrayLevel(0x40) : GetTone(ThemeColorFamily.Neutral, 98);
        colors["SurfaceContainerLowest"] = dark ? GrayLevel(0x1B) : GetTone(ThemeColorFamily.Neutral, 100);
        colors["SurfaceContainerLow"] = dark ? Color.FromRgb(0x25, 0x25, 0x26) : GetTone(ThemeColorFamily.Neutral, 96);
        colors["SurfaceContainer"] = dark ? GrayLevel(0x2D) : GetTone(ThemeColorFamily.Neutral, 94);
        colors["SurfaceContainerHigh"] = dark ? GrayLevel(0x33) : GetTone(ThemeColorFamily.Neutral, 92);
        colors["SurfaceContainerHighest"] = dark ? GrayLevel(0x3C) : GetTone(ThemeColorFamily.Neutral, 90);
        colors["SidebarSurface"] = colors["Surface"];
        colors["Outline"] = GetTone(ThemeColorFamily.NeutralVariant, dark ? 60 : 50);
        colors["OutlineVariant"] = GetTone(ThemeColorFamily.NeutralVariant, dark ? 30 : 80);
        colors["InverseSurface"] = GetTone(ThemeColorFamily.Neutral, dark ? 90 : 20);
        colors["InverseOnSurface"] = GetTone(ThemeColorFamily.Neutral, dark ? 20 : 95);
        colors["InversePrimary"] = GetTone(ThemeColorFamily.Primary, dark ? 40 : 80);
        colors["SurfaceTint"] = colors["Primary"];
        colors["Scrim"] = GetTone(ThemeColorFamily.Neutral, 0);
        colors["Shadow"] = colors["Scrim"];
        Adjustment.Apply(colors);
        colors["SurfaceTint"] = colors["Primary"];
        colors["SidebarSurface"] = colors["Surface"];
        return new ReadOnlyDictionary<string, Color>(colors);
    }
}