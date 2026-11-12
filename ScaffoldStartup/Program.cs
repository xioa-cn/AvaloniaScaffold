using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Build;
using Scaffold.DiProvider.Attributes;
using Scaffold.Foundation.Views;
using Scaffold.Mvvm.Module;

namespace ScaffoldStartup;

[UsingAutoModule]
public static class Program {
    [STAThread]
    static void Main(string[] args) {
        AvaloniaApp.CreateApplication<App>()
            .AddStartupCommands(args)
            .AddProjectModule()
            .AddUsingModuleKeys()
            .BuildServiceProvider()
            .BuildLocatorModules()
            .BuildUsingModules()
            .BuildAvaloniaApp()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}