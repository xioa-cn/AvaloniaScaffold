using Avalonia.Controls;
using Scaffold.DiProvider.Attributes;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[ScaffoldView<MainViewModel>("Main",PropertyName = "Main")]
public partial class MainWindow : Window {
    public MainWindow() {
        InitializeComponent();
    }
}