using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<UserViewModel>(nameof(UserViewModel))]
public partial class UserPage : UserControl {
    [ScaffoldConstructor(ServiceKeyed = nameof(UserPage), ServiceType = typeof(Control))]
    public UserPage() {
        InitializeComponent();
    }
}