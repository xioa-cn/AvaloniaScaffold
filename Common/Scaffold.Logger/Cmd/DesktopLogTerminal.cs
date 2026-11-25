using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Scaffold.Logger.Cmd;

/// <summary>通过临时文件向独立日志窗口传递日志，不改变全局标准流。</summary>
internal sealed class DesktopLogTerminal : IDisposable {
    private readonly string _directory;
    private readonly string _readyPath;
    private readonly EventHandler _exitHandler;
    private bool _disposed;

    private DesktopLogTerminal(string directory, TextWriter writer) {
        _directory = directory;
        _readyPath = Path.Combine(directory, "ready");
        Writer = writer;
        _exitHandler = (_, _) => Dispose();
        AppDomain.CurrentDomain.ProcessExit += _exitHandler;
    }

    public TextWriter Writer { get; }
    public bool SupportsAnsi { get; private set; } = !OperatingSystem.IsWindows();
    private Process? _viewer;
    private IntPtr _viewerWindow;
    public void Activate() {
        if (_viewer is { HasExited: false }) CheckDebugger.ActivateWindow(_viewerWindow);
    }
    public bool IsOpen => !_disposed && (_viewer is null || !_viewer.HasExited) && File.Exists(_readyPath);

    /// <summary>等待终端脚本的就绪标记；启动失败或超过五秒则撤销本次会话。</summary>
    public static DesktopLogTerminal? TryOpen() {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS()) return null;
        if (OperatingSystem.IsLinux() && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"))) return null;

        string? directory = null;
        DesktopLogTerminal? session = null;
        try {
            directory = Path.Combine(Path.GetTempPath(), $"scaffold-console-{Guid.NewGuid():N}");
            if (OperatingSystem.IsWindows()) Directory.CreateDirectory(directory);
            else Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            var logPath = Path.Combine(directory, "output.log");
            var stream = new FileStream(logPath, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            session = new DesktopLogTerminal(directory,
                TextWriter.Synchronized(new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true }));

            if (OperatingSystem.IsWindows()) {
                var powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
                var command = "$ErrorActionPreference = 'Stop'; try { $Host.UI.RawUI.WindowTitle = 'Scaffold Logs'; " +
                    "Add-Type -Name Window -Namespace Scaffold -MemberDefinition '[DllImport(\"kernel32.dll\")] public static extern IntPtr GetConsoleWindow(); [DllImport(\"user32.dll\")] public static extern bool ShowWindow(IntPtr h, int n); [DllImport(\"user32.dll\")] public static extern bool IsWindowVisible(IntPtr h); " +
                    "[DllImport(\"kernel32.dll\")] public static extern IntPtr GetStdHandle(int id); [DllImport(\"kernel32.dll\")] public static extern bool GetConsoleMode(IntPtr handle, out uint mode); [DllImport(\"kernel32.dll\")] public static extern bool SetConsoleMode(IntPtr handle, uint mode);'; " +
                    "$stdout = [Scaffold.Window]::GetStdHandle(-11); [uint32]$mode = 0; $ansi = [Scaffold.Window]::GetConsoleMode($stdout, [ref]$mode) -and [Scaffold.Window]::SetConsoleMode($stdout, ($mode -bor 5)); " +
                    "$hwnd = [Scaffold.Window]::GetConsoleWindow(); [void][Scaffold.Window]::ShowWindow($hwnd, 5); if (![Scaffold.Window]::IsWindowVisible($hwnd)) { throw 'Windows 未显示日志控制台。' }; " +
                    "$stream = [IO.File]::Open((Join-Path (Get-Location) 'output.log'), 'Open', 'Read', 'ReadWrite, Delete'); $reader = [IO.StreamReader]::new($stream); " +
                    "try { Write-Host 'Waiting for application logs...'; [IO.File]::WriteAllText((Join-Path (Get-Location) 'ready'), (\"{0},{1}\" -f $hwnd.ToInt64(), $ansi)); " +
                    $"while (Get-Process -Id {Environment.ProcessId} -ErrorAction SilentlyContinue) {{ " +
                    "while ($null -ne ($line = $reader.ReadLine())) { [Console]::WriteLine($line) }; Start-Sleep -Milliseconds 150 } } finally { $reader.Dispose() } } catch { [IO.File]::WriteAllText((Join-Path (Get-Location) 'error'), $_.Exception.Message) }";
                using var viewer = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "conhost.exe")) {
                    UseShellExecute = true, WorkingDirectory = directory,
                    Arguments = $"\"{powershell}\" -NoLogo -NoProfile -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(command))
                });
                if (viewer != null) {
                    var timeout = Stopwatch.StartNew();
                    while (!viewer.HasExited && timeout.Elapsed < TimeSpan.FromSeconds(10)) {
                        if (session.IsOpen && File.ReadAllText(session._readyPath).Split(',') is [var windowHandle, var ansi] &&
                            long.TryParse(windowHandle, out var handle) && handle != 0 && bool.TryParse(ansi, out var supportsAnsi)) {
                            session.SupportsAnsi = supportsAnsi;
                            session._viewerWindow = (IntPtr)handle;
                            session._viewer = Process.GetProcessById(viewer.Id);
                            return session;
                        }
                        Thread.Sleep(50);
                    }
                    if (!viewer.HasExited) viewer.Kill();
                }
                var errorPath = Path.Combine(directory, "error");
                var error = File.Exists(errorPath) ? File.ReadAllText(errorPath) : "日志窗口未在规定时间内就绪。";
                session.Dispose();
                throw new InvalidOperationException(error);
            }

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
            _viewer?.Dispose();
        }
        finally {
            RemoveFiles(_directory);
        }
    }

    private static void RemoveFiles(string directory) {
        try {
            // 仅清理本次生成的已知文件，不递归删除临时目录。
            foreach (var name in new[] { "ready", "error", "output.log", "console.command" })
                File.Delete(Path.Combine(directory, name));
            Directory.Delete(directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            // 异常退出或终端尚在收尾时可能留下临时文件，不阻断程序关闭。
        }
    }
}
