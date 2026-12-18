using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Quartz;
using Scaffold.DependencyInjection.Background;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.TaskManagementCenter;

public static class TaskManagementExtensions {
    /// <summary>在根容器调用一次，自动补齐三个执行器。已有的队列容量、定点并发和 Quartz 配置优先。</summary>
    /// <param name="services">Host 的服务集合。必须在 AddSharedService 封存共享服务之前调用。</param>
    /// <returns>原集合，可继续链式注册。模块通过 ITaskManagementCenter 使用同一个中心。</returns>
    public static IServiceCollection AddTaskManagementCenter(this IServiceCollection services) {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(d => d.ServiceType == typeof(TaskManagementCenter))) return services;
        var shared = ServiceDescriptor.Singleton<ITaskManagementCenter>(sp => sp.GetRequiredService<TaskManagementCenter>());
        services.ConfigureSharedServices(registry => registry.Register(shared));
        services.AddLogging();
        services.TryAddSingleton(TimeProvider.System);
        if (!services.Any(d => !d.IsKeyedService && d.ServiceType == typeof(IBackgroundWorkQueue)))
            services.AddBackgroundWork();
        services.AddScheduledTimeWork();
        if (!services.Any(d => !d.IsKeyedService && d.ServiceType == typeof(ISchedulerFactory)))
            services.AddScaffoldQuartz();

        services.AddSingleton<TaskManagementCenter>();
        services.Add(shared);
        services.AddTransient(sp => new TaskManagementCenter.DispatchJob(sp.GetRequiredService<TaskManagementCenter>()));
        // Host 默认逆序停止托管服务，中心必须在队列与 Quartz 之后登记。
        services.AddHostedService(sp => sp.GetRequiredService<TaskManagementCenter>());
        return services;
    }
}
