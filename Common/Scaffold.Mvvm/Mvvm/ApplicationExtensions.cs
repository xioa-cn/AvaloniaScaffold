using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scaffold.Configuration.Settings;
using Scaffold.DependencyInjection.Build;
using Scaffold.DependencyInjection.Extensions;

namespace Scaffold.Mvvm.Mvvm;

public static class ApplicationExtensions {
    /// <summary>
    /// 构建 application 的主窗体
    /// </summary>
    /// <param name="appBuilder"></param>
    /// <returns></returns>
    public static AppBuilder UseStartup(this AppBuilder appBuilder, Func<StartupSetting, string>? selectView = null) {
        var serviceProvider = ScaffoldDiCollection.ServiceProvider()!;
        var startupSetting = serviceProvider.GetRequiredService<IOptions<StartupSetting>>().Value;
        appBuilder.StartupView(startupSetting.Module, selectView?.Invoke(startupSetting) ?? startupSetting.ViewKeyed, startupSetting.WindowKeyed);
        return appBuilder;
    }
}