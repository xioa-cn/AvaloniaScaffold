using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;

namespace Scaffold.Foundation.Views.Windows;

public sealed record LibraryBadge(string Name, string Version, Avalonia.Media.IBrush Accent);

[Component]
public partial class AboutPage : UserControl {
    private static LibraryBadge Badge(string name, string version, string color) => new(name, version, Avalonia.Media.Brush.Parse(color));
    public static LibraryBadge[] WorkspaceLibraries { get; } = [
        Badge("Avalonia", "12.1.6", "#5943A6"), Badge("CommunityToolkit.Mvvm", "8.4.2", "#16698C"),
        Badge("Irihi.Ursa.Themes.Semi", "2.3.1", "#A03465"), Badge("Semi.Avalonia", "12.1.0.1", "#006E65")];
    public static LibraryBadge[] ModuleLibraries { get; } = [
        Badge("Microsoft.Extensions.DependencyInjection", "10.0.15", "#375599"), Badge("Microsoft.CodeAnalysis.CSharp", "5.0.0", "#774294")];
    public static LibraryBadge[] DataLibraries { get; } = [
        Badge("SqlSugarCore", "5.1.4.221", "#966016"), Badge("Microsoft.Extensions.Logging", "10.0.15", "#346631"),
        Badge("NLog", "6.2.1", "#A03D38")];
    public static string VersionLabel => $"V {typeof(AboutPage).Assembly.GetName().Version?.ToString(3)}";
    [ScaffoldConstructor(ServiceType = typeof(Control), ServiceKeyed = nameof(AboutPage), ServiceLifetime = ServiceLifetime.Transient)]
    public AboutPage() => InitializeComponent();
}
