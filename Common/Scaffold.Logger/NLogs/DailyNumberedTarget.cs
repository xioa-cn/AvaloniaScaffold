using System.Globalization;
using System.Text;
using NLog;
using NLog.Common;
using NLog.Targets;

namespace Scaffold.Logger.NLogs;

internal sealed class DailyNumberedTarget(string root, long sizeLimit, int retainDays) : TargetWithLayout {
    private const string Marker = ".scaffold-numbered-logs";
    internal const string UserActions = "UserActions";
    private static readonly object DayDirectoryLock = new();
    internal bool IsUserActionTarget { get; init; }
    private string? _folder;
    internal bool SplitByLevel { get; init; }
    private static readonly string[] LevelFolders = ["trace", "debug", "info", "warning", "error", "fatal"];
    private readonly Dictionary<string, Volume> _volumes = new();
    private Timer? _flushTimer;
    private bool _flushScheduled;

    protected override void Write(LogEventInfo logEvent) {
        var day = logEvent.TimeStamp.Date;
        var folder = Path.Combine(root, day.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
        if (_folder != folder) {
            CloseFiles();
            lock (DayDirectoryLock) {
                EnsureFolder(folder);
                RemoveExpired(day);
            }
            _folder = folder;
        }
        var destination = IsUserActionTarget ? Path.Combine(folder, UserActions) :
            SplitByLevel ? Path.Combine(folder, LevelFolders[logEvent.Level.Ordinal]) : folder;
        if (!_volumes.TryGetValue(destination, out var volume)) {
            if (destination != folder) EnsureFolder(destination);
            _volumes[destination] = volume = new Volume(destination);
        }
        volume.Write(Encoding.UTF8.GetBytes(Layout.Render(logEvent) + Environment.NewLine), sizeLimit);
        if (logEvent.Level >= LogLevel.Error) volume.Flush();
        else if (!_flushScheduled) {
            _flushTimer ??= new Timer(FlushBuffered);
            _flushTimer.Change(250, Timeout.Infinite);
            _flushScheduled = true;
        }
    }

    private void FlushBuffered(object? state) {
        lock (SyncRoot) {
            _flushScheduled = false;
            foreach (var volume in _volumes.Values) {
                try { volume.Flush(); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) {
                    InternalLogger.Warn(error, "Cannot flush buffered numbered log file");
                }
            }
        }
    }

    protected override void FlushAsync(AsyncContinuation continuation) {
        Exception? failure = null;
        lock (SyncRoot) {
            foreach (var volume in _volumes.Values) {
                try { volume.Flush(); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { failure ??= error; }
            }
        }
        continuation(failure);
    }

    private static void EnsureFolder(string folder) {
        Directory.CreateDirectory(folder);
        if (File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("日志目录不能是链接。");
        if (File.Exists(Path.Combine(folder, Marker))) return;
        if (Directory.EnumerateFileSystemEntries(folder).Any()) throw new IOException("日志目录已被其他文件占用。");
        using var marker = File.Create(Path.Combine(folder, Marker));
    }

    private sealed class Volume(string folder) : IDisposable {
        private int _number = Math.Max(1, Directory.EnumerateFiles(folder, "*.log").Select(Number).DefaultIfEmpty().Max());
        private FileStream? _stream;
        private bool _dirty;
        private FileStream Open() => new(Path.Combine(folder, _number.ToString(CultureInfo.InvariantCulture) + ".log"), FileMode.Append, FileAccess.Write, FileShare.Read);
        public void Write(byte[] bytes, long limit) {
            _stream ??= Open();
            if (_stream.Position > 0 && _stream.Position + bytes.Length > limit) {
                Dispose();
                _number = checked(_number + 1);
                _stream = Open();
            }
            _stream.Write(bytes);
            _dirty = true;
        }
        public void Flush() {
            if (!_dirty) return;
            _stream!.Flush();
            _dirty = false;
        }
        public void Dispose() { _stream?.Dispose(); _stream = null; _dirty = false; }
    }
    private static int Number(string path) => int.TryParse(Path.GetFileNameWithoutExtension(path), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private void RemoveExpired(DateTime day) {
        foreach (var folder in new DirectoryInfo(root).EnumerateDirectories()) {
            if (folder.Attributes.HasFlag(FileAttributes.ReparsePoint) || !DateTime.TryParseExact(folder.Name, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
                date > day.AddDays(-retainDays) || !File.Exists(Path.Combine(folder.FullName, Marker))) continue;
            try {
                foreach (var level in LevelFolders.Append(UserActions)) {
                    var child = new DirectoryInfo(Path.Combine(folder.FullName, level));
                    if (!child.Exists || child.Attributes.HasFlag(FileAttributes.ReparsePoint) || !File.Exists(Path.Combine(child.FullName, Marker))) continue;
                    foreach (var file in child.EnumerateFiles("*.log")) {
                        if (Number(file.Name) > 0 && !file.Attributes.HasFlag(FileAttributes.ReparsePoint)) file.Delete();
                    }
                    File.Delete(Path.Combine(child.FullName, Marker));
                    if (!child.EnumerateFileSystemInfos().Any()) child.Delete();
                }
                foreach (var file in folder.EnumerateFiles("*.log")) {
                    if ((Number(file.Name) > 0 || file.Name == "error.log" || System.Text.RegularExpressions.Regex.IsMatch(file.Name, @"^error_[0-9]{8}_[0-9]+\.log$")) && !file.Attributes.HasFlag(FileAttributes.ReparsePoint)) file.Delete();
                }
                File.Delete(Path.Combine(folder.FullName, Marker));
                if (!folder.EnumerateFileSystemInfos().Any()) folder.Delete();
            } catch (Exception error) when (error is IOException or UnauthorizedAccessException) {
                NLog.Common.InternalLogger.Warn(error, "Cannot clean expired log folder {0}", folder.FullName);
            }
        }
    }

    private void CloseFiles() { foreach (var volume in _volumes.Values) volume.Dispose(); _volumes.Clear(); }
    protected override void CloseTarget() {
        lock (SyncRoot) {
            _flushTimer?.Dispose();
            _flushTimer = null;
            _flushScheduled = false;
            CloseFiles();
            _folder = null;
        }
        base.CloseTarget();
    }
}
