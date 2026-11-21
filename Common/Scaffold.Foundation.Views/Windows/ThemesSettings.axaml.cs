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
        SizeChanged += (_, args) => UpdateLayoutMode(args.NewSize.Width >= 900);
        SeedPicker.AddHandler(InputElement.PointerReleasedEvent, CommitPickerColor, RoutingStrategies.Bubble, handledEventsToo: true);
        SeedPicker.AddHandler(InputElement.KeyUpEvent, CommitPickerColor, RoutingStrategies.Bubble, handledEventsToo: true);
        DetachedFromVisualTree += (_, _) => (DataContext as ThemesViewModel)?.FlushPendingColor();
    }

    private void UpdateLayoutMode(bool wide) {
        if ((Grid.GetColumn(PreviewColumn) == 1) == wide) return;
        Workspace.ColumnDefinitions[1].Width = wide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        Workspace.ColumnSpacing = wide ? 16 : 0;
        Grid.SetColumn(PreviewColumn, wide ? 1 : 0);
        Grid.SetRow(PreviewColumn, wide ? 0 : 1);
        PreviewColumn.Margin = wide ? new Thickness(0) : new Thickness(0, 16, 0, 0);
    }

    private void CommitPickerColor(object? sender, RoutedEventArgs args) => (DataContext as ThemesViewModel)?.FlushPendingColor();
}