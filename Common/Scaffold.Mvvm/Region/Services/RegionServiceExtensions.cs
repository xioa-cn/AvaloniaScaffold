using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Scaffold.Mvvm.Navigation.Services;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Mvvm.Region.Services;

public static class RegionServiceExtensions {
    /// <summary>为测试或独立区域场景注册本地服务；使用模块共享服务时不要调用此方法。</summary>
    /// <param name="services">接收注册描述的服务集合；页面解析仍按 ScaffoldDiCollection 中的容器注册名进行。</param>
    /// <returns>原服务集合，支持链式调用。</returns>
    public static IServiceCollection AddScaffoldRegions(this IServiceCollection services) {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<NavigationRegistry>(_ => new NavigationRegistry());
        services.TryAddSingleton<INavigationService>(provider => provider.GetRequiredService<NavigationRegistry>());
        services.TryAddSingleton<RegionManager>(provider => new RegionManager(provider.GetRequiredService<NavigationRegistry>()));
        services.TryAddSingleton<IRegionManager>(provider => provider.GetRequiredService<RegionManager>());
        return services;
    }
}
