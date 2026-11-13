using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Scaffold.Configuration;

public static class ConfigurationExtensions {
    /// <summary>
    /// 注册 IConfiguration
    /// </summary>
    /// <param name="serviceCollection"></param>
    /// <param name="basePath"></param>
    /// <param name="jsonFileName"></param>
    /// <returns></returns>
    public static IServiceCollection AddConfiguration(this IServiceCollection serviceCollection,
        string? basePath = null, string? jsonFileName = null) {
        basePath ??= AppDomain.CurrentDomain.BaseDirectory;
        jsonFileName ??= "appSettings.json";
        serviceCollection.TryAddSingleton<IConfiguration>(_ =>
            new ConfigurationBuilder()
                .SetBasePath(basePath)
                .AddJsonFile(jsonFileName, optional: true, reloadOnChange: false)
                .Build()
        );

        return serviceCollection;
    }
}