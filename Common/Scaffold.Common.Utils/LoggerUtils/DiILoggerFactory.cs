using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Scaffold.Common.Utils.LoggerUtils;

public static class DiILoggerFactory {
    public static ILogger? StartupLogger { get; private set; }

    public static ILoggerFactory? LoggerFactory { get; private set; }

    public static IServiceCollection AddLoggerFactoryUtil(this IServiceCollection serviceCollection,
        ILoggerFactory loggerFactory) {
        LoggerFactory = loggerFactory;
        StartupLogger = loggerFactory.CreateLogger("Startup");
        StartupLogger.LogInformation("开始初始化应用");
        return serviceCollection;
    }
}