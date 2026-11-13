using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.Configuration;

public static class SharedOptionsExtensions {
    /// <summary>
    /// 共享 IOptions
    /// </summary>
    /// <param name="services"></param>
    /// <param name="sectionName"></param>
    /// <typeparam name="TOptions"></typeparam>
    /// <returns></returns>
    public static IServiceCollection AddSharedOptions<TOptions>(
        this IServiceCollection services,
        string sectionName)
        where TOptions : class {
        services.AddOptions<TOptions>().BindConfiguration(sectionName);

        SharedServiceCollection.Instance.Register<IOptions<TOptions>>(provider =>
            new OptionsManager<TOptions>(
                provider.GetRequiredService<IOptionsFactory<TOptions>>()));

        return services;
    }
}