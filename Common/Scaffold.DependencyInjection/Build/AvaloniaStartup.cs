using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.DiProvider.Attributes;

namespace Scaffold.DependencyInjection.Build;

public static class AvaloniaStartup {
    public static AppBuilder StartupView(this AppBuilder appBuilder, string moduleName,
        string viewName) {
        return appBuilder.AfterSetup(builder => {
            var serviceProvider = ScaffoldDiCollection.ServiceProvider(moduleName);

            if (serviceProvider is null) {
                throw new InvalidOperationException("Not Found KeyedServiceProvider " + moduleName);
            }

            var view = serviceProvider.GetRequiredKeyedService<Window>(viewName);


            if (view is IScaffoldDataContext scaffoldDataContext) {
                scaffoldDataContext.SetDataContext(serviceProvider);
            }

            switch (builder.Instance?.ApplicationLifetime) {
                case IClassicDesktopStyleApplicationLifetime desktop: {
                    desktop.MainWindow = view;
                    break;
                }
                case ISingleViewApplicationLifetime singleViewApp: {
                    singleViewApp.MainView = view;
                    break;
                }

                default:
                    throw new InvalidOperationException("启动视图需要桌面或单视图应用生命周期，请使用对应的 Avalonia 启动入口。");
            }
        });
    }
}