using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Configuration.Settings;

public enum AppLifetime {
    Desktop,
    View
}

public class StartupSetting {
    public double WindowWidth { get; set; } = 1280;
    public double WindowHeight { get; set; } = 720;
    public AppLifetime Lifetime { get; set; }
    public required string Module { get; set; }
    public required string ViewKeyed { get; set; }
    public string? WindowKeyed { get; set; }
}

public static class StartupSettingHelper {
    /// <summary>
    /// 注册 appSetting 里的 Startup
    /// </summary>
    /// <param name="serviceCollection"></param>
    /// <returns></returns>
    public static IServiceCollection AddStartupSetting(this IServiceCollection serviceCollection) {
        serviceCollection.AddSharedOptions<StartupSetting>("Startup");

        return serviceCollection;
    }
}