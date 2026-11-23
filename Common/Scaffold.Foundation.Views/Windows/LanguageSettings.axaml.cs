using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Automation;
using Avalonia.Media;
using Avalonia.Interactivity;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Foundation.Views.Models;

namespace Scaffold.Foundation.Views.Windows;

[Component]
public partial class LanguageSettings : UserControl {
    private static readonly Dictionary<string, string> Catalog = new() {
        ["zh_cn"] = "中文", ["en_us"] = "English", ["de_de"] = "Deutsch", ["fr_fr"] = "Français",
        ["es_es"] = "Español", ["pt_pt"] = "Português", ["ru_ru"] = "Русский", ["ja_jp"] = "日本語",
        ["ko_kr"] = "한국어", ["ar_eg"] = "العربية", ["he_il"] = "עברית", ["tr_tr"] = "Türkçe",
        ["it_it"] = "Italiano", ["nl_nl"] = "Nederlands", ["sv_se"] = "Svenska", ["pl_pl"] = "Polski",
        ["cs_cz"] = "Čeština", ["hu_hu"] = "Magyar", ["ro_ro"] = "Română", ["uk_ua"] = "Українська",
        ["vi_vn"] = "Tiếng Việt", ["fi_fi"] = "Suomi", ["et_ee"] = "Eesti"
    };

    private static string NormalizeKey(string key) => key.Replace('-', '_').ToLowerInvariant();

    [ScaffoldConstructor(ServiceKeyed = nameof(LanguageSettings), ServiceType = typeof(Control))]
    public LanguageSettings() => InitializeComponent();

    private void OnPickerSizeChanged(object? sender, SizeChangedEventArgs args) => UpdateColumns();

    private void UpdateColumns() {
        if (Picker.ItemsPanelRoot is UniformGrid grid)
            grid.Columns = Math.Clamp((int)(Picker.Bounds.Width / 190), 1, 4);
    }

    private void OnLanguagePickerLoaded(object? sender, RoutedEventArgs args) {
        if (sender is not ListBox picker) return;
        picker.SelectionChanged -= OnLanguageChanged;
        var supported = LangSource.SupportedLanguages.ToDictionary(NormalizeKey);
        var options = Catalog.Keys.Union(supported.Keys).Select(key => {
            if (!Catalog.TryGetValue(key, out var label)) {
                try {
                    label = CultureInfo.GetCultureInfo(key.Replace('_', '-')).NativeName;
                }
                catch (CultureNotFoundException) {
                    label = key;
                }
            }

            var enabled = supported.TryGetValue(key, out var languageKey);
            Resources.TryGetResource($"Flag_{key}", ActualThemeVariant, out var flag);
            var item = new ListBoxItem {
                Content = label, DataContext = languageKey, IsEnabled = enabled,
                Tag = flag is IImage image
                    ? new Image { Source = image, Width = 24, Height = 16 }
                    : new TextBlock { Text = key.Split('_', '-')[0].ToUpperInvariant() }
            };
            item.Classes.Add("language");
            AutomationProperties.SetName(item, label);
            var parts = key.Split('_', 2);
            AutomationProperties.SetAutomationId(item,
                parts.Length == 2 ? $"{parts[0]}-{parts[1].ToUpperInvariant()}" : key);
            ToolTip.SetTip(item, label);
            return item;
        }).ToArray();
        picker.ItemsSource = options;
        picker.SelectedItem = options.FirstOrDefault(option =>
            option.IsEnabled && Equals(option.DataContext, LangManager.Instance.CurrentLanguage));
        picker.SelectionChanged += OnLanguageChanged;
        UpdateColumns();
    }

    private static void OnLanguageChanged(object? sender, SelectionChangedEventArgs args) {
        if (sender is ListBox { SelectedItem: ListBoxItem { IsEnabled: true, DataContext: string key } }) {
            LangManager.Instance.ChangeLang(key);
            if (!Design.IsDesignMode) AppearancePreferences.Save();
        }
    }
}