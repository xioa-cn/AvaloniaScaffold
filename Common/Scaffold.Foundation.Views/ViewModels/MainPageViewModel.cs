using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Desktops;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class MainPageViewModel : IAutomaticGeneration {
    [Inject] [FromContainer] private readonly IDesktopToplevel _toplevel;

    public static bool IsDesktop => Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime;

    [InjectionConstructor]
    [ScaffoldConstructor(ServiceKeyed = nameof(MainPageViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public partial MainPageViewModel();

    public void ConstructionInitialization() {
        if (IsDesktop) _toplevel.ChangeSize(new Size(100, 500));
    }
}