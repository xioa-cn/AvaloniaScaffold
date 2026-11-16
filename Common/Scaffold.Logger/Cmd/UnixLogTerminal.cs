using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Scaffold.Logger.Cmd;

/// <summary>通过用户私有临时文件，将日志传递给 Unix 桌面终端，不改变全局标准流。</summary>
internal sealed class UnixLogTerminal : IDisposable {
    private readonly string _directory;
    private readonly string _readyPath;
    private readonly EventHandler _exitHandler;
    private bool _disposed;

    private UnixLogTerminal(string directory, TextWriter writer) {
        _directory = directory;
        _readyPath = Path.Combine(directory, "ready");
        Writer = writer;
        _exitHandler = (_, _) => Dispose();
        AppDomain.CurrentDomain.ProcessExit += _exitHandler;
    }

    public TextWriter Writer { get; }
    public bool IsOpen => !_disposed && File.Exists(_readyPath);

    /// <summary>等待终端脚本的就绪标记；启动失败或超过五秒则撤销本次会话。</summary>
    public static UnixLogTerminal? TryOpen() {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS()) return null;
        if (OperatingSystem.IsLinux() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"))) return null;

        string? directory = null;
        UnixLogTerminal? session = null;
        try {
            directory = Path.Combine(Path.GetTempPath(), $"scaffold-console-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            var logPath = Path.Combine(directory, "output.log");
            var stream = new FileStream(logPath, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            session = new UnixLogTerminal(directory,
                TextWriter.Synchronized(new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true }));

            var scriptPath = Path.Combine(directory, "console.command");
            var owner = Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
            // 路径作为单独的 shell 字面量引用，防止空格、引号或特殊字符改变命令含义。
            var script = "#!/bin/sh\n" +
                $"cd {Quote(directory)} || exit 1\n" +
                "[ -f output.log ] || exit 1\n" +
                "tail -n +1 -f output.log &\n" +
                "tail_pid=$!\n" +
                "trap 'kill \"$tail_pid\" 2>/dev/null; rm -f ready' 0\n" +
                "trap 'exit 0' 1 2 15\n" +
                "touch ready\n" +
                $"while kill -0 {owner} 2>/dev/null && [ -f output.log ] && kill -0 \"$tail_pid\" 2>/dev/null; do sleep 1; done\n";
            File.WriteAllText(scriptPath, script, new UTF8Encoding(false));
            File.SetUnixFileMode(scriptPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

            if (LaunchTerminal(scriptPath)) {
                var timeout = Stopwatch.StartNew();
                while (timeout.Elapsed < TimeSpan.FromSeconds(5)) {
                    if (session.IsOpen) return session;
                    Thread.Sleep(50);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception) {
            // 桌面终端属于可选功能，失败时不影响原有日志目的地。
        }

        if (session is not null) session.Dispose();
        else if (directory is not null) RemoveFiles(directory);
        return null;
    }

    private static bool LaunchTerminal(string scriptPath) {
        if (OperatingSystem.IsMacOS())
            return Start("/usr/bin/open", "-a", "Terminal", scriptPath);

        // 不拼接用户命令，参数通过 ArgumentList 逐项传递；只尝试 PATH 中存在的终端。
        foreach (var terminal in new[] { "x-terminal-emulator", "gnome-terminal", "konsole", "xfce4-terminal", "xterm" }) {
            var executable = FindExecutable(terminal);
            if (executable is null) continue;
            var launched = terminal switch {
                "gnome-terminal" => Start(executable, "--", "/bin/sh", scriptPath),
                "xfce4-terminal" => Start(executable, "--disable-server", "--execute", "/bin/sh", scriptPath),
                _ => Start(executable, "-e", "/bin/sh", scriptPath)
            };
            if (launched) return true;
        }
        return false;
    }

    private static bool Start(string executable, params string[] arguments) {
        var startInfo = new ProcessStartInfo(executable) { UseShellExecute = false };
        foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);
        try {
            using var process = Process.Start(startInfo);
            return process is not null;
        }
        catch (Win32Exception) {
            return false;
        }
    }

    private static string? FindExecutable(string name) {
        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator)) {
            if (!Path.IsPathFullyQualified(directory)) continue;
            var path = Path.Combine(directory, name);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    private static string Quote(string value) => "'" + value.Replace("'", "'\"'\"'", StringComparison.Ordinal) + "'";

    public void Dispose() {
        if (_disposed) return;
        _disposed = true;
        AppDomain.CurrentDomain.ProcessExit -= _exitHandler;
        try {
            Writer.Dispose();
        }
        finally {
            RemoveFiles(_directory);
        }
    }

    private static void RemoveFiles(string directory) {
        try {
            // 仅清理本次生成的已知文件，不递归删除临时目录。
            foreach (var name in new[] { "ready", "output.log", "console.command" })
                File.Delete(Path.Combine(directory, name));
            Directory.Delete(directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            // 异常退出或终端尚在收尾时可能留下临时文件，不阻断程序关闭。
        }
    }
}
