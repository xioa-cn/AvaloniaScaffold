using System.Text.Json;
using System.Text.Json.Serialization;

namespace Scaffold.Logger.NLogs;

public sealed record FileLogSettings(string Directory = "logs", string MinimumLevel = "Info", int ArchiveMiB = 10, int RetainDays = 30, bool DailyNumberedFiles = false) {
    public bool SeparateErrors { get; init; }
    public bool SplitByLevel { get; init; }
    public string Format { get; init; } = "Detailed";
    public Dictionary<string, string> ModuleLevels { get; init; } = new();
    public bool AsyncWrites { get; init; }
    public int QueueLimit { get; init; } = 10000;
    public bool DiscardOnOverflow { get; init; }

    public static Dictionary<string, string> ParseRules(string text) {
        var rules = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
            var parts = line.Split('=', StringSplitOptions.TrimEntries);
            if (parts is not [var category, var level] || !ValidCategory(category) || !Levels.Contains(level) || !rules.TryAdd(category, level))
                throw new ArgumentException($"模块规则无效或重复：{line}。请使用 命名空间=级别。");
        }
        return rules;
    }

    private static bool ValidCategory(string category) => category.Split('.').All(part => part.Length > 0 && part.All(ch => char.IsLetterOrDigit(ch) || ch == '_'));
    private static string SettingsPath => Path.Combine(AppContext.BaseDirectory, "settings", "nlog.json");
    public static IReadOnlyList<string> Levels { get; } = Array.AsReadOnly(new[] { "Trace", "Debug", "Info", "Warn", "Error", "Fatal" });
    public string ResolveDirectory() => Path.GetFullPath(Directory, AppContext.BaseDirectory);

    private void Validate() {
        if (Format is not ("Simple" or "Detailed" or "Json") || QueueLimit is < 1 or > 1000000 || ModuleLevels == null ||
            ModuleLevels.Any(pair => !ValidCategory(pair.Key) || !Levels.Contains(pair.Value)) || ModuleLevels.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ModuleLevels.Count)
            throw new ArgumentException("日志格式、模块规则或队列容量无效。");
        if (string.IsNullOrWhiteSpace(Directory) || Directory.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || Directory.Contains("${"))
            throw new ArgumentException("请输入有效的日志目录。");
        _ = ResolveDirectory();
        if (!Levels.Contains(MinimumLevel) || ArchiveMiB is < 1 or > 1024 || RetainDays is < 1 or > 3650)
            throw new ArgumentException("日志级别或归档范围无效。");
    }

    public static FileLogSettings Load() {
        try {
            var settings = JsonSerializer.Deserialize(File.ReadAllText(SettingsPath), FileLogJsonContext.Default.FileLogSettings)
                ?? throw new JsonException("日志配置为空。");
            settings.Validate();
            return settings;
        } catch (FileNotFoundException) { return new(); }
          catch (DirectoryNotFoundException) { return new(); }
    }

    public void Save() {
        Validate();
        System.IO.Directory.CreateDirectory(ResolveDirectory());
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        var temp = SettingsPath + $".{Guid.NewGuid():N}.tmp";
        try {
            File.WriteAllText(temp, JsonSerializer.Serialize(this, FileLogJsonContext.Default.FileLogSettings));
            File.Move(temp, SettingsPath, true);
        } finally { File.Delete(temp); }
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(FileLogSettings))]
internal partial class FileLogJsonContext : JsonSerializerContext { }
