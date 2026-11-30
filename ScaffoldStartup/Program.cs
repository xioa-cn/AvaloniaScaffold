using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scaffold.Authorization.AuthorizationMapper;
using Scaffold.Common.Utils.LoggerUtils;
using Scaffold.Configuration;
using Scaffold.Configuration.Settings;
using Scaffold.DependencyInjection.Build;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.DependencyInjection.Shared;
using Scaffold.DiProvider.Attributes;
using Scaffold.Foundation.Views;
using Scaffold.Foundation.Views.ComTray;
using Scaffold.Logger;
using Scaffold.Mvvm.Desktops;
using Scaffold.Mvvm.Input;
using Scaffold.Resources;
using Scaffold.Mvvm.Module;
using Scaffold.Mvvm.Mvvm;

namespace ScaffoldStartup;

[UsingAutoModule]
public static class Program {
    [STAThread]
    static void Main(string[] args) {
        using var loggerFactory = MSDIExtensions.CreateLoggerFactory();
        AvaloniaApp.CreateApplication<App>()
            .DetectionPreventOverOpening("1327916255@qq.com")
            .AddLoggerFactoryUtil(loggerFactory)
            .AddLogger(DiILoggerFactory.LoggerFactory!)
            .AddStartupCommands(args)
            .AddConfiguration()
            .AddStartupSetting()
            .AddAuthorizationSetting()
            .AddAuthorizationMapperWithChildren(sp =>
                sp.GetRequiredService<IOptions<AuthorizationSetting>>().Value)
            .AddProjectModule(ModuleCollection.AddLocatorModules)
            .AddUsingModule()
            .AddSharedService()
            .BuildServiceProviderAndOpenChild()
            .BuildUsingModules()
            .UseModule()
            .UseDesktopToplevel()
            .BuildAvaloniaApp()
            .AfterSetup(_ => Scaffold.Foundation.Views.Models.AppearancePreferences.Restore())
            .UseStartup(Scaffold.Foundation.Views.Windows.LoginStartup.SelectView)
            .UseThemedAppTrayIcon(
                LocalTrayIcon.Create(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources",
                    "logo.png")),
                menu: new LocalNativeMenu()
            )
            .UseAppNameBinding<LangSource>(LangSource.Instance,lang => lang.MainPage_Navigation_Brand)
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}