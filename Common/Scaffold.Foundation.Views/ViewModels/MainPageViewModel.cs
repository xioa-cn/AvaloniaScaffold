using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class MainPageViewModel {
    public static bool IsDesktop => Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime;

    [ScaffoldConstructor(ServiceKeyed = nameof(MainPageViewModel),ServiceLifetime = ServiceLifetime.Singleton)]
    public MainPageViewModel() {
    }
}