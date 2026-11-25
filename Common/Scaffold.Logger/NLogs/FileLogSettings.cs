using System.Text.Json;
using System.Text.Json.Serialization;

namespace Scaffold.Logger.NLogs;

public sealed record FileLogSettings(string Directory = "logs", string MinimumLevel = "Info", int ArchiveMiB = 10, int RetainDays = 30) {
    private static string SettingsPath => Path.Combine(AppContext.BaseDirectory, "settings", "nlog.json");
    public static IReadOnlyList<string> Levels { get; } = Array.AsReadOnly(new[] { "Trace", "Debug", "Info", "Warn", "Error", "Fatal" });
    public string ResolveDirectory() => Path.GetFullPath(Directory, AppContext.BaseDirectory);

    private void Validate() {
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
