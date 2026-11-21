using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;

namespace Scaffold.Foundation.Views.Windows;

[Component]
public partial class NotificationsPage : UserControl {
    [ScaffoldConstructor(ServiceType = typeof(Control), ServiceKeyed = nameof(NotificationsPage),
        ServiceLifetime = ServiceLifetime.Transient)]
    public NotificationsPage() => InitializeComponent();
}