using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<ThemesViewModel>("ThemesViewModel")]
public partial class ThemesSettings : UserControl {
    [ScaffoldConstructor(ServiceKeyed = nameof(ThemesSettings), ServiceType = typeof(Control))]
    public ThemesSettings() {
        InitializeComponent();
        DetachedFromVisualTree += (_, _) => (DataContext as ThemesViewModel)?.FlushPendingColor();
    }
}