using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Configuration.Settings;

public class AuthorizationSetting {
    public AuthorizationSetting() {
    }

    public string ConnectionString { get; set; }
}

public static class AuthorizationSettingHelper {
    /// <summary>
    /// 注册 appSetting 里的 Startup
    /// </summary>
    /// <param name="serviceCollection"></param>
    /// <returns></returns>
    public static IServiceCollection AddAuthorizationSetting(this IServiceCollection serviceCollection) {
        serviceCollection.AddSharedOptions<AuthorizationSetting>("Authorization");

        return serviceCollection;
    }
}