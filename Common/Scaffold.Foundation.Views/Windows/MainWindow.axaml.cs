using Avalonia.Controls;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<MainViewModel>("Main")]
public partial class MainWindow : Window {
    [ScaffoldConstructor(ServiceType = typeof(Window),ServiceKeyed = nameof(MainWindow))]
    public MainWindow() {
        InitializeComponent();
    }
}