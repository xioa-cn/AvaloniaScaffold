using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Mvvm.Desktops;

public static class DesktopExtensions {
    public static IServiceProvider UseDesktopToplevel(this IServiceProvider serviceProvider) {
        var desktopToplevel = serviceProvider.GetRequiredService<IDesktopToplevel>();
        desktopToplevel.Window(() =>
            (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow
            ?? throw new InvalidOperationException("桌面主窗口尚未初始化。"));
        return serviceProvider;
    }
}