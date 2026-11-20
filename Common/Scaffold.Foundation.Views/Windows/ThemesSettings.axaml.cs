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
        SizeChanged += (_, args) => UpdateLayoutMode(args.NewSize.Width >= 1000);
        SeedPicker.AddHandler(InputElement.PointerReleasedEvent, CommitPickerColor, RoutingStrategies.Bubble, handledEventsToo: true);
        SeedPicker.AddHandler(InputElement.KeyUpEvent, CommitPickerColor, RoutingStrategies.Bubble, handledEventsToo: true);
        DetachedFromVisualTree += (_, _) => (DataContext as ThemesViewModel)?.FlushPendingColor();
    }

    private void UpdateLayoutMode(bool wide) {
        if ((Grid.GetColumn(Palette) == 1) == wide) return;
        Workspace.ColumnDefinitions[0].Width = new GridLength(wide ? 3 : 1, GridUnitType.Star);
        Workspace.ColumnDefinitions[1].Width = wide ? new GridLength(2, GridUnitType.Star) : new GridLength(0);
        Workspace.ColumnSpacing = wide ? 20 : 0;
        Grid.SetColumn(Palette, wide ? 1 : 0);
        Grid.SetRow(Palette, wide ? 0 : 3);
        Grid.SetRowSpan(Palette, wide ? 3 : 1);
        Palette.Margin = wide ? new Thickness(0) : new Thickness(0, 16, 0, 0);
    }

    private void CommitPickerColor(object? sender, RoutedEventArgs args) => (DataContext as ThemesViewModel)?.FlushPendingColor();
}