using Avalonia.Controls;
using Scaffold.DiProvider.Attributes;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[ScaffoldView<MainViewModel>]
public partial class MainWindow : Window {
    public MainWindow() {
        InitializeComponent();
    }
}