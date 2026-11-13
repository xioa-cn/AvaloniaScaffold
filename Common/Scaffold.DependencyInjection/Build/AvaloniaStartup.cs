using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Extensions;

namespace Scaffold.DependencyInjection.Build;

public static class AvaloniaStartup {
    public static IServiceProvider StartupView(this IServiceProvider serviceProvider, string moduleName,
        string viewName) {
        var app = serviceProvider.GetRequiredService<Application>();


        switch (app.ApplicationLifetime) {
            case IClassicDesktopStyleApplicationLifetime desktop:
                desktop.MainWindow = ScaffoldDiCollection.ServiceProvider(moduleName)
                    ?.GetRequiredKeyedService<Window>(viewName);
                break;
            case ISingleViewApplicationLifetime singleViewApp:
                singleViewApp.MainView = ScaffoldDiCollection.ServiceProvider(moduleName)
                    ?.GetRequiredKeyedService<Control>(viewName);
                break;
        }


        return serviceProvider;
    }
}