using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<ProfileViewModel>(nameof(ProfileViewModel))]
public partial class ProfilePage : UserControl {
    [ScaffoldConstructor(ServiceType = typeof(Control), ServiceKeyed = nameof(ProfilePage), ServiceLifetime = ServiceLifetime.Transient)]
    public ProfilePage() => InitializeComponent();
}
