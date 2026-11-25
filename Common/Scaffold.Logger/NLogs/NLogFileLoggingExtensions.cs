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
        var root = Path.GetFullPath(directory ?? settings.ResolveDirectory());
        builder.Services.TryAddEnumerable(
            Microsoft.Extensions.DependencyInjection.ServiceDescriptor
                .Singleton<ILoggerProvider, NLogLoggerProvider>(_ => {
                    var factory = new LogFactory();
                    factory.Configuration = FileLogConfiguration.Build(factory, settings, root);
                    return new NLogLoggerProvider(new NLogProviderOptions { ShutdownOnDispose = true }, factory);
                }));
        return builder;
    }
}