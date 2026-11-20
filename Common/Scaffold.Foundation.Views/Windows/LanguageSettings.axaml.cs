using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.Windows;

[Component]
public partial class LanguageSettings : UserControl {
    [ScaffoldConstructor(ServiceKeyed = nameof(LanguageSettings), ServiceType = typeof(Control))]
    public LanguageSettings() => InitializeComponent();

    private void OnLanguagePickerLoaded(object? sender, RoutedEventArgs args) {
        if (sender is not ComboBox picker) return;
        picker.SelectionChanged -= OnLanguageChanged;
        var options = LangSource.SupportedLanguages.Select(key => {
            string label;
            try { label = CultureInfo.GetCultureInfo(key.Replace('_', '-')).NativeName; }
            catch (CultureNotFoundException) { label = key; }
            return new ComboBoxItem { Content = label, Tag = key };
        }).ToArray();
        picker.ItemsSource = options;
        picker.SelectedItem = options.FirstOrDefault(option => Equals(option.Tag, LangManager.Instance.CurrentLanguage));
        picker.SelectionChanged += OnLanguageChanged;
    }

    private static void OnLanguageChanged(object? sender, SelectionChangedEventArgs args) {
        if (sender is ComboBox { SelectedItem: ComboBoxItem { Tag: string key } }) LangManager.Instance.ChangeLang(key);
    }
}
