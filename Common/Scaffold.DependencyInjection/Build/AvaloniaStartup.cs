using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.DiProvider.Attributes;

namespace Scaffold.DependencyInjection.Build;

public static class AvaloniaStartup {
    public static AppBuilder StartupView(this AppBuilder appBuilder, string moduleName,
        string viewName, string? windowName) {
        return appBuilder.AfterSetup(builder => {
            var serviceProvider = ScaffoldDiCollection.ServiceProvider(moduleName)
                ?? throw new InvalidOperationException("Not Found KeyedServiceProvider " + moduleName);

            switch (builder.Instance?.ApplicationLifetime) {
                case IClassicDesktopStyleApplicationLifetime desktop: {
                    var window = serviceProvider.GetRequiredKeyedService<Window>(windowName);
                    desktop.MainWindow = window;
                    PreventOverOpening.AttachWindow(window);
                    if (window is IScaffoldDataContext windowScaffoldDataContext) {
                        windowScaffoldDataContext.SetDataContext(serviceProvider);
                    }
                    try {
                        window.Content = CreateView();
                    }
                    catch {
                        // ignored
                    }

                    break;
                }
                case ISingleViewApplicationLifetime singleViewApp: {
                    singleViewApp.MainView = CreateView();
                    break;
                }

                default:
                    throw new InvalidOperationException("启动视图需要桌面或单视图应用生命周期，请使用对应的 Avalonia 启动入口。");
            }

            return;

            Control CreateView() {
                var view = serviceProvider.GetRequiredKeyedService<Control>(viewName);
                if (view is IScaffoldDataContext scaffoldDataContext) {
                    scaffoldDataContext.SetDataContext(serviceProvider);
                }
                return view;
            }
        });
    }
}