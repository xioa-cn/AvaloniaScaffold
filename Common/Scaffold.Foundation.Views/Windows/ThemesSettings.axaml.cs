using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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
        SeedPicker.AddHandler(InputElement.PointerReleasedEvent, CommitPickerColor, RoutingStrategies.Bubble, handledEventsToo: true);
        SeedPicker.AddHandler(InputElement.KeyUpEvent, CommitPickerColor, RoutingStrategies.Bubble, handledEventsToo: true);
        DetachedFromVisualTree += (_, _) => (DataContext as ThemesViewModel)?.FlushPendingColor();
    }

    private void CommitPickerColor(object? sender, RoutedEventArgs args) => (DataContext as ThemesViewModel)?.FlushPendingColor();
}