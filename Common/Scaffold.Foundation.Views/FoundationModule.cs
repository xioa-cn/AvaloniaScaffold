using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Package.Startup;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.Windows;
using Scaffold.Mvvm.Module;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Foundation.Views;

[DependencyGraph(RelativePath = "./DependencyGraph.md")]
[LanguageDetection(Source = "Locales", Instance = true, Generator = "LangSource")]
[SingletonModule]
[ModuleName("Common", GeneratorClassName = "ScaffoldFoundationViewsCfg")]
public partial class FoundationModule : ScaffoldModule {
    public override void StartupCommand(StartupCommand? command = null) {
    }

    public override void RegisterTypes(IServiceCollection servicesCollection) {
        servicesCollection.AddFoundationModule();
        servicesCollection.AddTransient<CreateLoginPage>(provider => () => {
            var page = provider.GetRequiredKeyedService<Control>(nameof(LoginPage));
            ((IScaffoldDataContext)page).SetDataContext(provider);
            return page;
        });
    }

    [RouterGen(typeof(INavigationService), ScaffoldFoundationViewsCfg.Module)]
    [RouteRegister(RegisterType = typeof(INavigationService), RegisterMethod = "CommNavigationRegister")]
    public override void OnInitialized(IServiceProvider containerProvider) {
        var navigationService = containerProvider.GetRequiredService<INavigationService>();
        navigationService.AddAccessRule(Models.SidebarFile.CanNavigate);
        navigationService.Register<Control, Welcome>(nameof(Welcome), ScaffoldFoundationViewsCfg.Module, nameof(Welcome));
        navigationService.Register<Control, SettingsAuthPage>("SettingsAuthPage", ScaffoldFoundationViewsCfg.Module,
            "SettingsAuthPage");
        navigationService.Register<Control, MainPage>("MainPage", ScaffoldFoundationViewsCfg.Module, "MainPage");
        navigationService.Register<Control, AuthPage>("AuthPage", ScaffoldFoundationViewsCfg.Module, "AuthPage");
        navigationService.Register<Control, BtnAuthPage>("BtnAuthPage", ScaffoldFoundationViewsCfg.Module,
            "BtnAuthPage");
        // navigationService.Register<Control, BtnAuthDemoPage>("BtnAuthDemoPage", ScaffoldFoundationViewsCfg.Module,
        //     "BtnAuthDemoPage");

        navigationService.CommNavigationRegister();

        navigationService.Register<Control, UserPage>("UserPage", ScaffoldFoundationViewsCfg.Module, "UserPage");
        navigationService.Register<Control, RoutePage>("RoutePage", ScaffoldFoundationViewsCfg.Module, "RoutePage");
        navigationService.Register<Control, LanguageSettings>("LanguageSettings", ScaffoldFoundationViewsCfg.Module,
            "LanguageSettings");
        navigationService.Register<Control, NotificationsPage>("Notifications", ScaffoldFoundationViewsCfg.Module,
            nameof(NotificationsPage));
        navigationService.Register<Control, AboutPage>("About", ScaffoldFoundationViewsCfg.Module, nameof(AboutPage));
        navigationService.Register<Control, ProfilePage>(nameof(ProfilePage), ScaffoldFoundationViewsCfg.Module,
            nameof(ProfilePage));
        navigationService.Register<Control, ThemesSettings>("Themes", ScaffoldFoundationViewsCfg.Module,
            "ThemesSettings");
        // var t = containerProvider.GetRequiredService<IAuthorizationPermissionService>();
    }

    public override void OnShutdown() {
    }
}