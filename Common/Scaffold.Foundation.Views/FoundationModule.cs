using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Package.Startup;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.Windows;
using Scaffold.Mvvm.Module;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Foundation.Views;

[LanguageDetection(Source = "Locales", Instance = true, Generator = "LangSource")]
[SingletonModule]
[ModuleName("Common")]
public partial class FoundationModule : ScaffoldModule {
    public override void StartupCommand(StartupCommand? command = null) {
    }

    public override void RegisterTypes(IServiceCollection servicesCollection) {
        servicesCollection.AddFoundationModule();
    }

    [RouterGen(typeof(INavigationService), ScaffoldFoundationViewsCfg.Module)]
    public override void OnInitialized(IServiceProvider containerProvider) {
        var navigationService = containerProvider.GetRequiredService<INavigationService>();
        navigationService.Register<Control, MainPage>("MainPage", ScaffoldFoundationViewsCfg.Module, "MainPage");
        navigationService.Register<Control, AuthPage>("AuthPage", ScaffoldFoundationViewsCfg.Module, "AuthPage");
        navigationService.Register<Control, UserPage>("UserPage", ScaffoldFoundationViewsCfg.Module, "UserPage");
        navigationService.Register<Control, RoutePage>("RoutePage", ScaffoldFoundationViewsCfg.Module, "RoutePage");
        navigationService.Register<Control, LanguageSettings>("LanguageSettings", ScaffoldFoundationViewsCfg.Module, "LanguageSettings");
        navigationService.Register("Notifications", _ => new NotificationsPage(), ScaffoldFoundationViewsCfg.Module, typeof(NotificationsPage));
        navigationService.Register("About", _ => new AboutPage(), ScaffoldFoundationViewsCfg.Module, typeof(AboutPage));
        navigationService.Register<Control, ThemesSettings>("Themes", ScaffoldFoundationViewsCfg.Module,
            "ThemesSettings");
        // var t = containerProvider.GetRequiredService<IAuthorizationPermissionService>();
    }

    public override void OnShutdown() {
    }
}