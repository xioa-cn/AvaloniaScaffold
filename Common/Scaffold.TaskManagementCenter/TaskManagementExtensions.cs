using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Quartz;
using Scaffold.DependencyInjection.Background;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.TaskManagementCenter;

/// <summary>在根容器中注册任务中心、模块共享入口和执行计划所需的托管服务。</summary>
/// <remarks>
/// 先配置需要自定义的队列与 Quartz，再调用 AddTaskManagementCenter，最后调用 AddSharedService。
/// 两种重载都会读取可选的 TaskManagement 配置节，详见 <see cref="TaskManagementOptions"/>。
/// </remarks>
public static class TaskManagementExtensions {
    /// <summary>使用 Host 的日志配置注册任务中心，无需传入日志工厂。已有的队列容量、定点并发和 Quartz 配置优先。</summary>
    /// <param name="services">Host 的服务集合。必须在 AddSharedService 封存共享服务之前调用。</param>
    /// <returns>原集合，可继续链式注册。模块通过 ITaskManagementCenter 使用同一个中心。</returns>
    /// <exception cref="ArgumentNullException">传入的服务集合为 null。</exception>
    /// <exception cref="InvalidOperationException">首次注册时共享服务集合已经封存。</exception>
    /// <example>
    /// <code>
    /// services.AddBackgroundWork(capacity: 500)
    ///         .AddTaskManagementCenter()
    ///         .AddSharedService();
    /// </code>
    /// </example>
    public static IServiceCollection AddTaskManagementCenter(this IServiceCollection services) =>
        services.AddTaskManagementCenter(loggerFactory: null);

    /// <summary>按需为任务中心和巡检服务指定独立日志工厂。首次登记生效，多次调用不会重复注册或更换工厂。</summary>
    /// <param name="services">根容器的服务集合，在 AddSharedService 封存前调用。</param>
    /// <param name="loggerFactory">
    /// 调用方配置的日志工厂。传 null 时使用 Host 的日志配置。传入实例时只为任务中心和巡检服务创建分类日志，
    /// 其他服务仍使用 Host 的工厂。外部工厂由调用方在 Host 释放后自行释放。
    /// </param>
    /// <returns>传入的服务集合，可继续注册其他服务。</returns>
    /// <example><c>services.AddTaskManagementCenter(loggerFactory).AddSharedService();</c></example>
    public static IServiceCollection AddTaskManagementCenter(this IServiceCollection services,
        ILoggerFactory? loggerFactory) {
        ArgumentNullException.ThrowIfNull(services);
        // 以具体类型作为已登记标记。重复调用时也跳过下面的共享描述和托管服务注册。
        if (services.Any(d => d.ServiceType == typeof(TaskManagementCenter))) return services;
        // 根容器和子容器使用同一份服务描述，接口最终都指向根容器中的中心单例。
        var shared =
            ServiceDescriptor.Singleton<ITaskManagementCenter>(sp => sp.GetRequiredService<TaskManagementCenter>());
        services.ConfigureSharedServices(registry => registry.Register(shared));
        services.AddLogging();
        services.AddOptions<TaskManagementOptions>()
            // 创建选项时再查询根容器，允许稍后注册配置，也兼容只用代码配置的独立容器。
            .Configure<IServiceProvider>(static (options, provider) => {
                if (provider.GetService<IConfiguration>() is { } configuration)
                    configuration.GetSection(TaskManagementOptions.SectionName).Bind(options);
            })
            .Validate(o => o.MaxActiveTasks is not <= 0, "TaskManagement:MaxActiveTasks 必须为正整数或 null。")
            .Validate(o => o.MaxActiveTasksPerModule is not <= 0, "TaskManagement:MaxActiveTasksPerModule 必须为正整数或 null。")
            .Validate(o => o.MaxQuartzMutexWaiters is not < 0, "TaskManagement:MaxQuartzMutexWaiters 必须为非负整数或 null。")
            .Validate(o => o.WarningThreshold is not <= 0, "TaskManagement:WarningThreshold 必须为正整数或 null。")
            .Validate(o => !(o.WarningThreshold > o.MaxActiveTasks), "TaskManagement:WarningThreshold 不能超过 MaxActiveTasks。")
            .Validate(o => o.HistoryCapacity >= 0, "TaskManagement:HistoryCapacity 不能为负数。")
            .Validate(o => o.RunHistoryCapacity >= 0, "TaskManagement:RunHistoryCapacity 不能为负数。")
            .Validate(o => o.DeviceFailureThreshold is not <= 0, "TaskManagement:DeviceFailureThreshold 必须为正整数或 null。")
            .Validate(o => WorkTimeout.IsValid(o.DeviceCooldown), "TaskManagement:DeviceCooldown 必须为 1 至 4294967294 毫秒。")
            .Validate(o => WorkTimeout.IsValid(o.CancellationWarningAfter),
                "TaskManagement:CancellationWarningAfter 应为 null 或 1 至 4294967294 毫秒的时间段，例如 00:00:10。");
        if (loggerFactory is not null) {
            // 只覆盖这两个具体分类。替换根容器的 ILoggerFactory 会同时影响 Quartz、队列和所有模块。
            services.AddSingleton(_ => loggerFactory.CreateLogger<TaskManagementCenter>());
            services.AddSingleton(_ => loggerFactory.CreateLogger<TaskMonitorService>());
        }
        services.TryAddSingleton(TimeProvider.System);
        // 中心构造函数使用无键队列。仅注册了带键队列时，仍需提供默认实例。
        if (!services.Any(d => !d.IsKeyedService && d.ServiceType == typeof(IBackgroundWorkQueue)))
            services.AddBackgroundWork();
        // 定点执行器在自身扩展中检查重复注册，先前配置的并发数和通知缓冲策略会保留。
        services.AddScheduledTimeWork();

        if (!services.Any(d => !d.IsKeyedService && d.ServiceType == typeof(ISchedulerFactory))) {
            // 未配置 Quartz 时使用框架默认值，同时向模块共享调度器工厂。
            services.AddScaffoldQuartz();
        }
        else {
            // AddQuartz 只登记调度器。Quartz 会去重托管服务，不传配置以保留 Host 已有的启停策略。
            services.AddQuartzHostedService();
        }

        // 每个 Host 仅启动一个巡检服务，中心和 Host 必须使用同一个实例。
        services.AddSingleton<TaskMonitorService>();
        services.AddHostedService(sp => sp.GetRequiredService<TaskMonitorService>());
        services.AddSingleton<TaskManagementCenter>();
        services.Add(shared);
        // 每次触发创建轻量的分发作业，所有实例共享同一中心。显式工厂避免依赖反射查找内部构造函数。
        services.AddTransient(sp =>
            new TaskManagementCenter.DispatchJob(sp.GetRequiredService<TaskManagementCenter>()));
        // Host 默认逆序停止托管服务。先由中心取消所有计划，再停止巡检、Quartz 和队列。
        services.AddHostedService(sp => sp.GetRequiredService<TaskManagementCenter>());
        return services;
    }
}
