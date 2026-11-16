using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Scaffold.DependencyInjection.Shared;
using Scaffold.Logger.Debug;
using Scaffold.Logger.LogModels;

namespace Scaffold.Logger;

public static class MSDIExtensions {
    /// <summary>注册根容器日志，并为模块子容器共享日志工厂及登记泛型日志适配器。</summary>
    /// <remarks>
    /// 必须在 AddSharedService 之前调用一次，子容器无需重复调用 AddLogger 或 AddLogging。
    /// 父子容器共用 ILoggerFactory 及其全部 Provider；ILogger&lt;T&gt; 在各容器本地创建。
    /// 日志工厂由根容器释放，所有子容器应先于根容器释放。
    /// </remarks>
    public static IServiceCollection AddLogger(this IServiceCollection serviceCollection) {
        ArgumentNullException.ThrowIfNull(serviceCollection);
        serviceCollection.AddLogging(logging => {
            logging.ClearProviders();
            logging.SetMinimumLevel(LogLevel.Trace);

            logging.Services.AddSingleton<ILoggerProvider>(_ =>
                new ScaffoldConsoleLoggerProvider(minimumLevel: LoggerLevel.Trace, useColors: true));

            logging.AddFilter<ScaffoldConsoleLoggerProvider>(category: null, level: LogLevel.Trace);
        });
        var loggerFactory = serviceCollection.Single(descriptor =>
            !descriptor.IsKeyedService && descriptor.ServiceType == typeof(ILoggerFactory));
        var typedLogger = serviceCollection.Single(descriptor =>
            !descriptor.IsKeyedService && descriptor.ServiceType == typeof(ILogger<>));

        SharedServiceCollection.Instance.Register(loggerFactory);
        SharedServiceCollection.Instance.RegisterChild(typedLogger);
        return serviceCollection;
    }
}