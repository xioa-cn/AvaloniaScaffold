using Microsoft.Extensions.DependencyInjection;
using Quartz;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.DependencyInjection.Background;

public static class QuartzExtensions {
    /// <summary>在根容器注册 Quartz，由 Host 启停，并向模块子容器共享同一个调度器工厂。</summary>
    /// <remarks>在 AddSharedService 之前调用。可多次配置不同的作业和触发器；作业的构造依赖需要能从根容器的执行作用域解析。</remarks>
    public static IServiceCollection AddScaffoldQuartz(this IServiceCollection services, Action<IQuartzBuilder>? configure = null) {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(entry => entry.ServiceType == typeof(SharedServiceCollection)))
            throw new InvalidOperationException("请先调用 AddScaffoldQuartz，再调用 AddSharedService。");

        services.AddQuartz(configure);
        var factory = services.Last(entry => !entry.IsKeyedService && entry.ServiceType == typeof(ISchedulerFactory));
        if (!services.Any(entry => !entry.IsKeyedService && entry.ImplementationInstance is SharedServiceExtensions.HostRegistration registration &&
                                  ReferenceEquals(registration.Descriptor, factory))) {
            services.AddSingleton(new SharedServiceExtensions.HostRegistration(factory));
            services.AddQuartzHostedService(options => options.WaitForJobsToComplete = true);
        }
        return services;
    }
}