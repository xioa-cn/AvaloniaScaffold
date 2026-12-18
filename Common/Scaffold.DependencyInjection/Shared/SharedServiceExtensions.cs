using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.DependencyInjection.Shared;

public static class SharedServiceExtensions {
    internal sealed record HostRegistration(ServiceDescriptor Descriptor);
    private sealed record HostConfiguration(Action<SharedServiceCollection> Configure);

    /// <summary>在 AddSharedService 封存前配置当前 Host 的共享实例和子容器服务，不修改全局模板。</summary>
    public static IServiceCollection ConfigureSharedServices(this IServiceCollection services,
        Action<SharedServiceCollection> configure) {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        if (services.Any(entry => entry.ServiceType == typeof(SharedServiceCollection)))
            throw new InvalidOperationException("请先登记共享服务，再调用 AddSharedService。");
        return services.AddSingleton(new HostConfiguration(configure));
    }

    internal static void AddHostShared(this IServiceCollection services, ServiceDescriptor descriptor) {
        if (services.Any(entry => entry.ServiceType == typeof(SharedServiceCollection)))
            throw new InvalidOperationException("请先登记共享服务，再调用 AddSharedService。");
        services.AddSingleton(new HostRegistration(descriptor));
        services.Add(descriptor);
    }
    /// <summary>
    /// 添加已经留存的共享服务
    /// </summary>
    /// <param name="serviceCollection"></param>
    /// <returns></returns>
    public static IServiceCollection AddSharedService(this IServiceCollection serviceCollection, SharedServiceCollection? template = null) {
        if (serviceCollection.Any(entry => entry.ServiceType == typeof(SharedServiceCollection)))
            throw new InvalidOperationException("当前父容器已添加共享服务。");
        var registry = (template ?? SharedServiceCollection.Instance).Snapshot();
        foreach (var entry in serviceCollection.Where(entry => !entry.IsKeyedService && entry.ServiceType == typeof(HostRegistration)))
            registry.Register(((HostRegistration)entry.ImplementationInstance!).Descriptor);
        foreach (var entry in serviceCollection.Where(entry => !entry.IsKeyedService && entry.ServiceType == typeof(HostConfiguration)))
            ((HostConfiguration)entry.ImplementationInstance!).Configure(registry);
        registry.AddToParent(serviceCollection);
        serviceCollection.AddSingleton(registry);
        return serviceCollection;
    }
}
