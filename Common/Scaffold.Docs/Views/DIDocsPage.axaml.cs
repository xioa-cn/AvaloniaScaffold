using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Scaffold.Modules.Scaffold.Docs.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;

namespace Scaffold.Modules.Scaffold.Docs.Views;

[Component]
public partial class DiDocsPage : UserControl {
    private async void CopySnippet(object? sender, RoutedEventArgs args) {
        if (sender is Button { DataContext: DocsSection { Code: { } code } } && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            await clipboard.SetTextAsync(code);
    }

    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsPage), ServiceType = typeof(Control), ServiceLifetime = ServiceLifetime.Transient)]
    public DiDocsPage() {
        InitializeComponent();
    }
}