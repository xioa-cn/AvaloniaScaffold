using NLog;
using NLog.Config;
using NLog.Layouts;
using NLog.Targets;
using NLog.Targets.Wrappers;

namespace Scaffold.Logger.NLogs;

internal static class FileLogConfiguration {
    internal static LoggingConfiguration Build(LogFactory factory, FileLogSettings settings, string root) {
        var config = new LoggingConfiguration(factory);
        Layout layout = settings.Format switch {
            "Simple" => "${longdate} [${level:uppercase=true}] ${message}${onexception:inner=${newline}${exception:format=tostring}}",
            "Json" => new JsonLayout {
                Attributes = {
                    new JsonAttribute("timestamp", "${date:format=o}"), new JsonAttribute("level", "${level:uppercase=true}"),
                    new JsonAttribute("category", "${logger}"), new JsonAttribute("message", "${message}"),
                    new JsonAttribute("exception", "${exception:format=tostring}"),
                    new JsonAttribute("properties", new JsonLayout { IncludeEventProperties = true }, false)
                }
            },
            _ => "${longdate} [${level:uppercase=true}] ${logger} | ${message}${onexception:inner=${newline}${exception:format=tostring}}"
        };
        FileTarget MakeFile(string name, string path) => new(name) {
            FileName = path, Layout = layout, ArchiveEvery = FileArchivePeriod.Day,
            ArchiveAboveSize = settings.ArchiveMiB * 1024L * 1024, ArchiveSuffixFormat = "_{1:yyyyMMdd}_{0:00}", MaxArchiveDays = settings.RetainDays
        };
        Target output = settings.DailyNumberedFiles
            ? new DailyNumberedTarget(root, settings.ArchiveMiB * 1024L * 1024, settings.RetainDays) { Name = "dailyFiles", Layout = layout, SplitByLevel = settings.SplitByLevel }
            : MakeFile("localFile", Path.Combine(root, "application.log"));
        if (settings.SeparateErrors) {
            var directory = settings.DailyNumberedFiles ? Path.Combine(root, "${date:format=yyyyMMdd}") : root;
            var errors = MakeFile("errorFile", Path.Combine(directory, "error.log"));
            output = new SplitGroupTarget("fileOutputs", output, new FilteringTargetWrapper("errorsOnly", errors, "level >= LogLevel.Error"));
        }
        if (settings.AsyncWrites) output = new AsyncTargetWrapper(output, settings.QueueLimit, settings.DiscardOnOverflow
            ? AsyncTargetWrapperOverflowAction.Discard : AsyncTargetWrapperOverflowAction.Block) { Name = "fileQueue" };

        var discard = new NullTarget("belowModuleLevel");
        var actionTarget = new DailyNumberedTarget(root, settings.ArchiveMiB * 1024L * 1024, settings.RetainDays) {
            Name = "userActionFiles", Layout = layout, IsUserActionTarget = true
        };
        config.AddRule(LogLevel.Trace, LogLevel.Fatal, new AsyncTargetWrapper(actionTarget, settings.QueueLimit,
            settings.DiscardOnOverflow ? AsyncTargetWrapperOverflowAction.Discard : AsyncTargetWrapperOverflowAction.Block) {
            Name = "userActionQueue"
        }, Scaffold.Exceptions.TrackingTags.TrackingTagsExtensions.LoggerCategory, final: true);
        foreach (var (category, level) in settings.ModuleLevels.OrderByDescending(pair => pair.Key.Length)) {
            foreach (var pattern in new[] { category, category + ".*", LogChannelCategories.File + category, LogChannelCategories.File + category + ".*" }) {
                config.AddRule(LogLevel.FromString(level), LogLevel.Fatal, output, pattern, final: true);
                config.AddRule(LogLevel.Trace, LogLevel.Fatal, discard, pattern, final: true);
            }
        }
        config.AddRule(LogLevel.FromString(settings.MinimumLevel), LogLevel.Fatal, output);
        return config;
    }
}
