using System.ComponentModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Foundation.Views.Models;
using Scaffold.Resources.Themes;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
[PropertiesSource]
public partial class ThemesViewModel : ViewModelBase {
    private Color _seed;
    private readonly SolidColorBrush _seedBrush = new();
    private bool _hasPendingColor;
    private string _seedText = string.Empty;
    private bool _hasError;
    private int _selectedMode;
    private ThemePreset? _selectedPreset;
    private ContrastAdjustment _adjustment = new();
    private IReadOnlyList<ThemeSwatch> _lightSwatches = Array.Empty<ThemeSwatch>();
    private IReadOnlyList<ThemeSwatch> _darkSwatches = Array.Empty<ThemeSwatch>();

    [ScaffoldConstructor(ServiceKeyed = "ThemesViewModel", ServiceType = typeof(ThemesViewModel))]
    public ThemesViewModel() {
        ApplySeedCommand = new ThemeCommand(ApplyText);
        ResetCommand = new ThemeCommand(() => {
            SetAdjustment(new());
            ApplyColor(Color.Parse("#6750A4"));
            SelectedMode = 0;
        });
        _selectedMode = Application.Current?.RequestedThemeVariant == ThemeVariant.Dark ? 2
            : Application.Current?.RequestedThemeVariant == ThemeVariant.Light ? 1 : 0;
        _seed = Design.IsDesignMode ? Color.Parse("#6750A4") : ThemeManager.CurrentSeedColor;
        if (!Design.IsDesignMode) _adjustment = ThemeManager.CurrentColors.Adjustment;
        Refresh(Design.IsDesignMode ? DynamicPalette.Create(_seed) : ThemeManager.CurrentColors);
    }

    public ICommand ApplySeedCommand { get; }
    public ICommand ResetCommand { get; }
    public bool AdjustmentEnabled { get => _adjustment.Enabled; set => SetAdjustment(_adjustment with { Enabled = value }); }
    public double TargetRatio { get => _adjustment.Ratio; set => SetAdjustment(_adjustment with { Ratio = value }); }
    public int ScopeIndex {
        get => (int)_adjustment.Scope;
        set { if (value is >= 0 and <= 2) SetAdjustment(_adjustment with { Scope = (ContrastScope)value }); }
    }
    public int ContrastPreset {
        get => TargetRatio switch { 4.5 => 0, 7 => 1, 12 => 2, _ => 3 };
        set { if (value is >= 0 and <= 2) TargetRatio = value switch { 0 => 4.5, 1 => 7, _ => 12 }; }
    }

    private void SetAdjustment(ContrastAdjustment next) {
        next = next.Normalize();
        if (next == _adjustment) return;
        _adjustment = next;
        if (!Design.IsDesignMode) {
            ThemeManager.SetContrast(next);
            AppearancePreferences.Save();
        }
        Refresh(Design.IsDesignMode ? DynamicPalette.Create(_seed, next) : ThemeManager.CurrentColors);
        OnPropertyChanged(nameof(AdjustmentEnabled));
        OnPropertyChanged(nameof(TargetRatio));
        OnPropertyChanged(nameof(ScopeIndex));
        OnPropertyChanged(nameof(ContrastPreset));
    }
    public IReadOnlyList<ThemePreset> Presets { get; } = ThemePalettes.All.Select(preset => new ThemePreset(preset)).ToArray();
    public IReadOnlyList<ThemeSwatch> LightSwatches => _lightSwatches;
    public IReadOnlyList<ThemeSwatch> DarkSwatches => _darkSwatches;
    public SolidColorBrush SeedBrush => _seedBrush;
    public string CurrentHex => $"#{_seed.R:X2}{_seed.G:X2}{_seed.B:X2}";
    public bool HasError { get => _hasError; private set => SetProperty(ref _hasError, value); }

    public string SeedText {
        get => _seedText;
        set {
            if (_seedText == value) return;
            _seedText = value;
            HasError = false;
            OnPropertyChanged();
        }
    }

    public ThemePreset? SelectedPreset {
        get => _selectedPreset;
        set {
            if (value is null || _selectedPreset == value) return;
            ApplyColor(value.SeedColor);
        }
    }

    public int SelectedMode {
        get => _selectedMode;
        set {
            if (value is < 0 or > 2 || _selectedMode == value) return;
            if (!Design.IsDesignMode) {
                ThemeManager.SetMode(value == 1 ? ThemeVariant.Light :
                    value == 2 ? ThemeVariant.Dark : ThemeVariant.Default);
                AppearancePreferences.Save();
            }

            _selectedMode = value;
            OnPropertyChanged();
        }
    }

    public Color SeedColor {
        get => _seed;
        set {
            var color = Color.FromRgb(value.R, value.G, value.B);
            if (color == _seed) return;
            _seed = color;
            _hasPendingColor = true;
            RefreshSeed();
        }
    }

    private void ApplyText() {
        var input = SeedText?.Trim() ?? string.Empty;
        if (input.Length != 7 || input[0] != '#' || !Color.TryParse(input, out var color)) {
            HasError = true;
            return;
        }

        ApplyColor(color);
    }

    public void FlushPendingColor() {
        if (_hasPendingColor) ApplyColor(_seed);
    }

    private void ApplyColor(Color color) {
        _hasPendingColor = false;
        if (!Design.IsDesignMode && color != ThemeManager.CurrentSeedColor) {
            ThemeManager.SetSeedColor(color);
            AppearancePreferences.Save();
        }
        _seed = color;
        Refresh(Design.IsDesignMode ? DynamicPalette.Create(color) : ThemeManager.CurrentColors);
    }

    private void Refresh(DynamicPalette colors) {
        RefreshSeed();
        if (_lightSwatches.Count == 0) {
            _lightSwatches = CreateSwatches(colors.Light);
            _darkSwatches = CreateSwatches(colors.Dark);
            OnPropertyChanged(nameof(LightSwatches));
            OnPropertyChanged(nameof(DarkSwatches));
        } else {
            foreach (var swatch in _lightSwatches) swatch.Update(colors.Light[swatch.Name], colors.Light["On" + swatch.Name]);
            foreach (var swatch in _darkSwatches) swatch.Update(colors.Dark[swatch.Name], colors.Dark["On" + swatch.Name]);
        }
    }

    private void RefreshSeed() {
        _seedBrush.Color = _seed;
        _seedText = CurrentHex;
        _selectedPreset = Presets.FirstOrDefault(preset => preset.SeedColor == _seed);
        HasError = false;
        OnPropertyChanged(nameof(SeedText));
        OnPropertyChanged(nameof(CurrentHex));
        OnPropertyChanged(nameof(SelectedPreset));
        OnPropertyChanged(nameof(SeedColor));
    }

    private static IReadOnlyList<ThemeSwatch> CreateSwatches(IReadOnlyDictionary<string, Color> colors) =>
        new[] { "Primary", "Secondary", "Tertiary", "PrimaryContainer", "Surface", "Error" }
            .Select(role => new ThemeSwatch(role, colors[role], colors["On" + role])).ToArray();

    private sealed class ThemeCommand(Action execute) : ICommand {
        public event EventHandler? CanExecuteChanged {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => execute();
    }
}

public sealed class ThemePreset(ThemePaletteInfo preset) {
    public Color SeedColor => preset.SeedColor;
    public PageCaption Caption { get; } = PageCaption.ForTheme(preset.Palette.ToString());
}

public sealed class ThemeSwatch(string name, Color background, Color foreground) : INotifyPropertyChanged {
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Name { get; } = name;
    public PageCaption Caption { get; } = PageCaption.ForTheme(name);
    public string Hex => $"#{Background.Color.R:X2}{Background.Color.G:X2}{Background.Color.B:X2}";
    public string ActualRatio => $"{ContrastAdjustment.Measure(Background.Color, Foreground.Color):0.00}:1";
    public SolidColorBrush Background { get; } = new(background);
    public SolidColorBrush Foreground { get; } = new(foreground);

    public void Update(Color background, Color foreground) {
        if (Background.Color != background) {
            Background.Color = background;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Hex)));
        }
        Foreground.Color = foreground;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ActualRatio)));
    }
}