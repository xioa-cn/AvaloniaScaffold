using Microsoft.Extensions.Logging;

namespace Scaffold.Logger.Debug;

public static class ScaffoldLoggerExtensions {
    public static void Trace(this ILogger logger, string message)
        => logger.LogTrace(message);

    public static void Debug(this ILogger logger, string message)
        => logger.LogDebug(message);

    public static void Info(this ILogger logger, string message)
        => logger.LogInformation(message);

    public static void Warn(this ILogger logger, string message)
        => logger.LogWarning(message);

    public static void Error(this ILogger logger, Exception? ex, string message)
        => logger.LogError(ex, message);

    public static void Fatal(this ILogger logger, Exception? ex, string message)
        => logger.LogCritical(ex, message);
}