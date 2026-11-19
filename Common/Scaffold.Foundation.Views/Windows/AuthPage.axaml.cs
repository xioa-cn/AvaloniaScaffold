using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<AuthViewModel>("AuthViewModel")]
public partial class AuthPage : UserControl {
    [ScaffoldConstructor(ServiceKeyed = nameof(AuthPage), ServiceType = typeof(Control))]
    public AuthPage() {
        InitializeComponent();
    }
}