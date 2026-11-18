using Avalonia.Controls;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<SettingsViewModel>(nameof(SettingsViewModel))]
public partial class MainPage : UserControl {
    [ScaffoldConstructor(ServiceType = typeof(Control), ServiceKeyed = nameof(MainPage))]
    public MainPage() {
        InitializeComponent();
    }
}