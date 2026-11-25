using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Scaffold.DependencyInjection.Shared;
using Scaffold.Logger.Cmd;
using Scaffold.Logger.Debug;
using Scaffold.Logger.LogModels;
using Scaffold.Logger.NLogs;

namespace Scaffold.Logger;

/// <summary>提供启动阶段日志工厂创建，以及根容器和模块子容器的日志注册。</summary>
public static class MSDIExtensions {
    /// <summary>立即创建可用的日志工厂，无需先构建应用的服务容器。</summary>
    /// <param name="configure">
    /// 可选的追加配置，在默认控制台注册之后执行；可调整过滤规则、添加文件 Provider，
    /// 或调用 ClearProviders 替换默认输出。
    /// </param>
    /// <returns>由调用方持有并负责释放的日志工厂。</returns>
    /// <remarks>
    /// 默认启用 Scaffold 彩色控制台及 Trace 以上日志。
    /// 创建工厂前自动检查 IDE 控制台环境，确保容器构建前的启动日志也能输出。
    /// 创建后即可调用 CreateLogger，随后将同一个工厂传入 AddLogger(ILoggerFactory)。
    /// configure 中的依赖属于日志工厂自己的内部容器，不能依赖尚未构建的应用容器服务。
    /// 应在所有子容器和根容器释放后，最后释放此工厂，以便记录容器关闭阶段的日志。
    /// </remarks>
    public static ILoggerFactory CreateLoggerFactory(Action<ILoggingBuilder>? configure = null) {
        CheckDebugger.Initialize();
        return LoggerFactory.Create(logging => {
            ConfigureDefaultLogging(logging);
            configure?.Invoke(logging);
        });
    }

    /// <summary>注册根容器日志，并为模块子容器共享日志工厂及登记泛型日志适配器。</summary>
    /// <remarks>
    /// 必须在 AddSharedService 之前调用一次，子容器无需重复调用 AddLogger 或 AddLogging。
    /// 父子容器共用 ILoggerFactory 及其全部 Provider；ILogger&lt;T&gt; 在各容器本地创建。
    /// 日志工厂由根容器释放，所有子容器应先于根容器释放。
    /// 注册时自动检查 IDE 控制台环境，无需在应用入口单独调用。
    /// </remarks>
    public static IServiceCollection AddLogger(this IServiceCollection serviceCollection) {
        ArgumentNullException.ThrowIfNull(serviceCollection);
        CheckDebugger.Initialize();
        serviceCollection.AddLogging(ConfigureDefaultLogging);
        RegisterSharedLogging(serviceCollection);
        return serviceCollection;
    }

    /// <summary>将启动阶段创建的日志工厂实例注册到根容器，并共享给全部模块子容器。</summary>
    /// <param name="serviceCollection">尚未构建的根容器服务集合。</param>
    /// <param name="loggerFactory">已经配置好的日志工厂，不会在此重新创建或包装。</param>
    /// <returns>传入的服务集合，支持链式调用。</returns>
    /// <exception cref="ArgumentNullException">服务集合或日志工厂为 null。</exception>
    /// <remarks>
    /// 必须在 AddSharedService 之前调用一次，不能与无参数 AddLogger 重复使用。
    /// 替换已有的非 keyed ILoggerFactory 注册，确保根容器与启动阶段使用同一实例。
    /// ILogger&lt;T&gt; 在各容器内创建，但使用同一个工厂及其 Provider，不要求包装对象引用相同。
    /// 工厂以外部实例注册，根容器和子容器均不会释放它；释放责任始终属于调用方。
    /// 本重载只接入已有工厂，不添加 Provider，也不改变过滤配置。
    /// 注册时自动检查 IDE 控制台环境；此前已输出的日志不会回放。
    /// 后续在应用服务集合上调用 AddLogging 不会将新增 Provider 或配置接入这个外部工厂；
    /// 应在 CreateLoggerFactory 的 configure 回调中完成配置。
    /// </remarks>
    public static IServiceCollection AddLogger(this IServiceCollection serviceCollection, ILoggerFactory loggerFactory) {
        ArgumentNullException.ThrowIfNull(serviceCollection);
        ArgumentNullException.ThrowIfNull(loggerFactory);

        CheckDebugger.Initialize();
        serviceCollection.AddLogging();
        serviceCollection.RemoveAll<ILoggerFactory>();
        // 必须使用实例注册，不能改成返回该实例的工厂，否则根容器会接管其释放。
        serviceCollection.AddSingleton<ILoggerFactory>(loggerFactory);
        RegisterSharedLogging(serviceCollection);
        return serviceCollection;
    }

    /// <summary>设置默认彩色控制台和独立的本地文件输出。</summary>
    private static void ConfigureDefaultLogging(ILoggingBuilder logging) {
        logging.ClearProviders();
        logging.SetMinimumLevel(LogLevel.Trace);
        logging.AddFilter<ScaffoldConsoleLoggerProvider>(LogChannelCategories.File, LogLevel.None);
        logging.Services.AddSingleton<ILoggerProvider>(_ =>
            new ScaffoldConsoleLoggerProvider(minimumLevel: LoggerLevel.Trace, useColors: true));
        logging.AddScaffoldFileLogging();
    }

    /// <summary>共享现有工厂描述，并为子容器登记依赖该工厂的泛型日志适配器。</summary>
    private static void RegisterSharedLogging(IServiceCollection serviceCollection) {
        var channels = ServiceDescriptor.Singleton(typeof(LogChannels<>), typeof(LogChannels<>));
        serviceCollection.Add(channels);
        SharedServiceCollection.Instance.RegisterChild(channels);
        var loggerFactory = serviceCollection.Single(descriptor =>
            !descriptor.IsKeyedService && descriptor.ServiceType == typeof(ILoggerFactory));
        var typedLogger = serviceCollection.Single(descriptor =>
            !descriptor.IsKeyedService && descriptor.ServiceType == typeof(ILogger<>));

        SharedServiceCollection.Instance.Register(loggerFactory);
        SharedServiceCollection.Instance.RegisterChild(typedLogger);
    }
}