using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using NLog;
using NLog.Config;
using NLog.Extensions.Logging;
using NLog.Targets;

namespace Scaffold.Logger.NLogs;

public static class NLogFileLoggingExtensions {
    public static ILoggingBuilder AddScaffoldFileLogging(this ILoggingBuilder builder, string? directory = null) {
        builder.AddFilter<NLogLoggerProvider>(LogChannelCategories.Console, Microsoft.Extensions.Logging.LogLevel.None);
        FileLogSettings settings;
        try { settings = FileLogSettings.Load(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException or NotSupportedException) {
            System.Diagnostics.Trace.TraceWarning("Invalid file logging settings: {0}", error.Message);
            settings = new();
        }
        var logPath = Path.Combine(Path.GetFullPath(directory ?? settings.ResolveDirectory()), "application.log");
        builder.Services.TryAddEnumerable(
            Microsoft.Extensions.DependencyInjection.ServiceDescriptor
                .Singleton<ILoggerProvider, NLogLoggerProvider>(_ => {
                    var factory = new LogFactory();
                    var config = new LoggingConfiguration(factory);
                    var file = new FileTarget("localFile") {
                        FileName = logPath,
                        Layout =
                            "${longdate} [${level:uppercase=true}] ${logger} | ${message}${onexception:inner=${newline}${exception:format=tostring}}",
                        ArchiveEvery = FileArchivePeriod.Day,
                        ArchiveAboveSize = settings.ArchiveMiB * 1024L * 1024,
                        ArchiveSuffixFormat = "_{1:yyyyMMdd}_{0:00}",
                        MaxArchiveDays = settings.RetainDays
                    };
                    config.AddRule(NLog.LogLevel.FromString(settings.MinimumLevel), NLog.LogLevel.Fatal, file);
                    factory.Configuration = config;
                    return new NLogLoggerProvider(new NLogProviderOptions { ShutdownOnDispose = true }, factory);
                }));
        return builder;
    }
}