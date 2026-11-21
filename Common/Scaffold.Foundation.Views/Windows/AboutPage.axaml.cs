using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;

namespace Scaffold.Foundation.Views.Windows;

[Component]
public partial class AboutPage : UserControl {
    public static string VersionLabel => $"V {typeof(AboutPage).Assembly.GetName().Version?.ToString(3)}";
    [ScaffoldConstructor(ServiceType = typeof(Control), ServiceKeyed = nameof(AboutPage), ServiceLifetime = ServiceLifetime.Transient)]
    public AboutPage() => InitializeComponent();
}
