using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Extensions;

namespace Scaffold.DependencyInjection.Build;

public static class AvaloniaStartup {
    public static AppBuilder StartupView(this AppBuilder appBuilder, string moduleName,
        string viewName) {
        return appBuilder.AfterSetup(builder => {
            switch (builder.Instance?.ApplicationLifetime) {
                case IClassicDesktopStyleApplicationLifetime desktop:
                    desktop.MainWindow = ScaffoldDiCollection.ServiceProvider(moduleName)
                        ?.GetRequiredKeyedService<Window>(viewName);
                    break;
                case ISingleViewApplicationLifetime singleViewApp:
                    singleViewApp.MainView = ScaffoldDiCollection.ServiceProvider(moduleName)
                        ?.GetRequiredKeyedService<Control>(viewName);
                    break;
                default:
                    throw new InvalidOperationException("启动视图需要桌面或单视图应用生命周期，请使用对应的 Avalonia 启动入口。");
            }
        });
    }
}