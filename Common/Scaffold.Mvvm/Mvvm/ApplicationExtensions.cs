using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scaffold.Configuration.Settings;
using Scaffold.DependencyInjection.Build;

namespace Scaffold.Mvvm.Mvvm;

public static class ApplicationExtensions {
    /// <summary>
    /// 构建 application 的主窗体
    /// </summary>
    /// <param name="serviceProvider"></param>
    /// <returns></returns>
    public static IServiceProvider UseStartup(this IServiceProvider serviceProvider) {
       var startupSetting = serviceProvider.GetRequiredService<IOptions<StartupSetting>>().Value;
       serviceProvider.StartupView(startupSetting.Module, startupSetting.ViewKeyed);
       return serviceProvider;
    }
}