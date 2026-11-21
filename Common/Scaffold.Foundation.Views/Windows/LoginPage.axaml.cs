using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<LoginViewModel>(nameof(LoginViewModel))]
public partial class LoginPage : UserControl {
    [ScaffoldConstructor(ServiceType = typeof(Control), ServiceLifetime = ServiceLifetime.Transient,
        ServiceKeyed = nameof(LoginPage))]
    public LoginPage() => InitializeComponent();
}
