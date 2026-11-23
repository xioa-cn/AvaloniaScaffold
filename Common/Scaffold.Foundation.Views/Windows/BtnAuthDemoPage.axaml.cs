using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.Authorization.AutoGen;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[AuthorizationScaffoldPage(nameof(BtnAuthDemoPage))]
[ScaffoldView<BtnAuthDemoViewModel>(nameof(BtnAuthDemoViewModel))]
[PageRouter<Control, BtnAuthDemoPage>(Target = nameof(BtnAuthDemoPage),
    ContainerName = ScaffoldFoundationViewsCfg.Module,
    ServiceKey = nameof(BtnAuthDemoPage))]
public partial class BtnAuthDemoPage : UserControl {
    [ScaffoldConstructor(ServiceKeyed = nameof(BtnAuthDemoPage), ServiceType = typeof(Control),
        ServiceLifetime = ServiceLifetime.Transient)]
    public BtnAuthDemoPage() => InitializeComponent();
}