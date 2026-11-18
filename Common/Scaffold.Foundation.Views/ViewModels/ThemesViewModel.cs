using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Resources.Themes;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
[PropertiesSource]
public partial class ThemesViewModel : ViewModelBase, INotifyPropertyChanged {
    private Color _seed;
    private readonly SolidColorBrush _seedBrush = new();
    private readonly DispatcherTimer _sliderTimer = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private string _seedText = string.Empty;
    private string _errorMessage = string.Empty;
    private int _selectedMode;
    private ThemePaletteInfo? _selectedPreset;
    private IReadOnlyList<ThemeSwatch> _lightSwatches = Array.Empty<ThemeSwatch>();
    private IReadOnlyList<ThemeSwatch> _darkSwatches = Array.Empty<ThemeSwatch>();

    [ScaffoldConstructor(ServiceKeyed = "ThemesViewModel", ServiceType = typeof(ThemesViewModel))]
    public ThemesViewModel() {
        _sliderTimer.Tick += (_, _) => FlushPendingColor();
        ApplySeedCommand = new ThemeCommand(ApplyText);
        ResetCommand = new ThemeCommand(() => {
            ApplyColor(Color.Parse("#6750A4"));
            SelectedMode = 0;
        });
        _selectedMode = Application.Current?.RequestedThemeVariant == ThemeVariant.Dark ? 2
            : Application.Current?.RequestedThemeVariant == ThemeVariant.Light ? 1 : 0;
        _seed = Design.IsDesignMode ? Color.Parse("#6750A4") : ThemeManager.CurrentSeedColor;
        Refresh(Design.IsDesignMode ? DynamicPalette.Create(_seed) : ThemeManager.CurrentColors);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public ICommand ApplySeedCommand { get; }
    public ICommand ResetCommand { get; }
    public IReadOnlyList<ThemePaletteInfo> Presets => ThemePalettes.All;
    public IReadOnlyList<string> Modes { get; } = new[] { "跟随系统", "浅色", "深色" };
    public IReadOnlyList<ThemeSwatch> LightSwatches => _lightSwatches;
    public IReadOnlyList<ThemeSwatch> DarkSwatches => _darkSwatches;
    public SolidColorBrush SeedBrush => _seedBrush;
    public string CurrentHex => $"#{_seed.R:X2}{_seed.G:X2}{_seed.B:X2}";
    public string ErrorMessage => _errorMessage;
    public bool HasError => _errorMessage.Length > 0;

    public string SeedText {
        get => _seedText;
        set {
            if (_seedText == value) return;
            FlushPendingColor();
            _seedText = value;
            SetError(string.Empty);
            Notify();
        }
    }

    public ThemePaletteInfo? SelectedPreset {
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
            }

            _selectedMode = value;
            Notify();
        }
    }

    public double Red {
        get => _seed.R;
        set => ApplyChannel(value, 0);
    }

    public double Green {
        get => _seed.G;
        set => ApplyChannel(value, 1);
    }

    public double Blue {
        get => _seed.B;
        set => ApplyChannel(value, 2);
    }

    private void ApplyText() {
        var input = SeedText?.Trim() ?? string.Empty;
        if (input.Length != 7 || input[0] != '#' || !Color.TryParse(input, out var color)) {
            SetError("请输入 #RRGGBB 格式的不透明颜色，例如 #009688。当前主题未改变。");
            return;
        }

        ApplyColor(color);
    }

    private void ApplyChannel(double value, int channel) {
        if (!double.IsFinite(value)) return;
        var component = (byte)Math.Round(Math.Clamp(value, 0, 255));
        var color = Color.FromRgb(channel == 0 ? component : _seed.R,
            channel == 1 ? component : _seed.G, channel == 2 ? component : _seed.B);
        if (color == _seed) return;
        _seed = color;
        RefreshSeed();
        if (!_sliderTimer.IsEnabled) _sliderTimer.Start();
    }

    public void FlushPendingColor() {
        if (!_sliderTimer.IsEnabled) return;
        _sliderTimer.Stop();
        ApplyColor(_seed);
    }

    private void ApplyColor(Color color) {
        _sliderTimer.Stop();
        if (!Design.IsDesignMode && color != ThemeManager.CurrentSeedColor) ThemeManager.SetSeedColor(color);
        _seed = color;
        Refresh(Design.IsDesignMode ? DynamicPalette.Create(color) : ThemeManager.CurrentColors);
    }

    private void Refresh(DynamicPalette colors) {
        RefreshSeed();
        if (_lightSwatches.Count == 0) {
            _lightSwatches = CreateSwatches(colors.Light);
            _darkSwatches = CreateSwatches(colors.Dark);
            Notify(nameof(LightSwatches));
            Notify(nameof(DarkSwatches));
        } else {
            foreach (var swatch in _lightSwatches) swatch.Update(colors.Light[swatch.Name], colors.Light["On" + swatch.Name]);
            foreach (var swatch in _darkSwatches) swatch.Update(colors.Dark[swatch.Name], colors.Dark["On" + swatch.Name]);
        }
    }

    private void RefreshSeed() {
        _seedBrush.Color = _seed;
        _seedText = CurrentHex;
        _selectedPreset = Presets.FirstOrDefault(preset => preset.SeedColor == _seed);
        SetError(string.Empty);
        foreach (var property in new[] {
                     nameof(SeedText), nameof(CurrentHex), nameof(SelectedPreset),
                     nameof(Red), nameof(Green), nameof(Blue)
                 }) Notify(property);
    }

    private static IReadOnlyList<ThemeSwatch> CreateSwatches(IReadOnlyDictionary<string, Color> colors) =>
        new[] { "Primary", "Secondary", "Tertiary", "PrimaryContainer", "Surface", "Error" }
            .Select(role => new ThemeSwatch(role, colors[role], colors["On" + role])).ToArray();

    private void SetError(string message) {
        _errorMessage = message;
        Notify(nameof(ErrorMessage));
        Notify(nameof(HasError));
    }

    private void Notify([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private sealed class ThemeCommand(Action execute) : ICommand {
        public event EventHandler? CanExecuteChanged {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => execute();
    }
}

public sealed class ThemeSwatch(string name, Color background, Color foreground) : INotifyPropertyChanged {
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Name { get; } = name;
    public string Hex => $"#{Background.Color.R:X2}{Background.Color.G:X2}{Background.Color.B:X2}";
    public SolidColorBrush Background { get; } = new(background);
    public SolidColorBrush Foreground { get; } = new(foreground);

    public void Update(Color background, Color foreground) {
        if (Background.Color != background) {
            Background.Color = background;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Hex)));
        }
        Foreground.Color = foreground;
    }
}