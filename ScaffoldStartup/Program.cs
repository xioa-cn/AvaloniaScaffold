using Avalonia;
using Scaffold.Configuration;
using Scaffold.Configuration.Settings;
using Scaffold.DependencyInjection.Build;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.DependencyInjection.Shared;
using Scaffold.DiProvider.Attributes;
using Scaffold.Logger;
using Scaffold.Resources;
using Scaffold.Mvvm.Module;
using Scaffold.Mvvm.Mvvm;

namespace ScaffoldStartup;

[UsingAutoModule]
public static class Program {
    [STAThread]
    static void Main(string[] args) {
        AvaloniaApp.CreateApplication<App>()
            .AddLogger()
            .AddStartupCommands(args)
            .AddConfiguration()
            .AddStartupSetting()
            .AddProjectModule(ModuleCollection.AddLocatorModules)
            .AddUsingModule()
            .AddSharedService()
            .BuildServiceProviderAndOpenChild()
            .BuildUsingModules()
            .UseModule()
            .BuildAvaloniaApp()
            .UseStartup()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}