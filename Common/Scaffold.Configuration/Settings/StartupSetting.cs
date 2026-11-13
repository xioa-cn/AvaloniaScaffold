using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Configuration.Settings;

public enum AppLifetime {
    Desktop,
    View
}

public class StartupSetting {
    public AppLifetime Lifetime { get; set; }
    public required string Module { get; set; }
    public required string ViewKeyed { get; set; }
}

public static class StartupSettingHelper {
    public static IServiceCollection AddStartupSetting(this IServiceCollection serviceCollection) {
        serviceCollection.AddSharedOptions<StartupSetting>("Startup");

        return serviceCollection;
    }
}