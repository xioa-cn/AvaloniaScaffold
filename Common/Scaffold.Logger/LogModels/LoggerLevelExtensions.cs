using Microsoft.Extensions.Logging;

namespace Scaffold.Logger.LogModels;

public static class LoggerLevelExtensions {
    public static LogLevel ToMsLogLevel(this LoggerLevel level)
    {
        return level switch
        {
            LoggerLevel.Trace => LogLevel.Trace,
            LoggerLevel.Debug => LogLevel.Debug,
            LoggerLevel.Info => LogLevel.Information,
            LoggerLevel.Warn => LogLevel.Warning,
            LoggerLevel.Error => LogLevel.Error,
            LoggerLevel.Fatal => LogLevel.Critical,
            _ => LogLevel.None
        };
    }

    public static LoggerLevel ToLoggerLevel(this LogLevel level)
    {
        return level switch
        {
            LogLevel.Trace => LoggerLevel.Trace,
            LogLevel.Debug => LoggerLevel.Debug,
            LogLevel.Information => LoggerLevel.Info,
            LogLevel.Warning => LoggerLevel.Warn,
            LogLevel.Error => LoggerLevel.Error,
            LogLevel.Critical => LoggerLevel.Fatal,
            _ => LoggerLevel.Info
        };
    }
}