using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Scaffold.Logger.Cmd;

/// <summary>管理 Windows、Linux 和 macOS 的 IDE 日志输出及手动日志终端。</summary>
/// <remarks>
/// Windows 应用应使用 WinExe；Linux/macOS 默认使用现有终端或 IDE，不自动打开新窗口。
/// Linux 桌面快捷方式应使用 Terminal=false；macOS 应以 GUI 应用包启动，否则文件管理器仍可能打开终端。
/// IDE 检测基于当前进程的祖先进程，是尽力识别而非调试器类型的可靠鉴权。
/// 不关闭或分离控制台，避免破坏 IDE 管道及正在进行的日志输出。
/// </remarks>
public static class CheckDebugger {
    private static readonly Lock SyncLock = new();
    private static bool _consoleOpened;
    private static readonly Lazy<Ide> CurrentIde = new(() =>
        OperatingSystem.IsWindows() ? DetectIde() : DetectUnixIde());
    private static UnixLogTerminal? _unixTerminal;

    /// <summary>是否使用 ANSI：Unix 终端及 Rider 捕获管道支持，普通文件重定向不启用。</summary>
    /// <remarks>祖先进程识别仅执行一次，标准输出句柄则实时检查，兼容手动开启控制台后的切换。</remarks>
    internal static bool UsesAnsiOutput {
        get {
            if (Volatile.Read(ref _unixTerminal)?.IsOpen == true) return true;
            if (OperatingSystem.IsWindows())
                return CurrentIde.Value == Ide.Rider && GetFileType(GetStdHandle(-11)) == 3;
            if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS()) return false;
            if (!Console.IsOutputRedirected)
                return !string.Equals(Environment.GetEnvironmentVariable("TERM"), "dumb", StringComparison.Ordinal);
            // 可定位的输出通常是文件；Rider 的捕获管道不可定位（ESPIPE）。
            return CurrentIde.Value == Ide.Rider && Seek(1, 0, 1) == -1 &&
                Marshal.GetLastPInvokeError() == 29;
        }
    }

    /// <summary>Unix 手动日志窗口仅接收 Scaffold 日志，不修改应用的全局标准输出。</summary>
    internal static TextWriter Output {
        get {
            var terminal = Volatile.Read(ref _unixTerminal);
            return terminal?.IsOpen == true ? terminal.Writer : Console.Out;
        }
    }

    /// <summary>在创建日志工厂前调用：Visual Studio 启动时打开控制台，Rider 不创建额外窗口。</summary>
    /// <returns>Windows 是否存在控制台，或 Unix 标准输出是否未被重定向；false 不代表 IDE 中不能输出日志。</returns>
    /// <remarks>
    /// Rider 的标准输出由 IDE 捕获，不进行重定向或重绑。
    /// 无法识别 IDE 时不弹窗，可通过 OpenConsole 手动开启。
    /// Linux/macOS 保留现有终端或 IDE 的标准输出，绝不自动拉起桌面终端。
    /// </remarks>
    public static bool Initialize() {
        if (!OperatingSystem.IsWindows()) return !Console.IsOutputRedirected;

        var ide = CurrentIde.Value;
        if (ide == Ide.VisualStudio) return OpenConsole();
        return GetConsoleWindow() != IntPtr.Zero;
    }

    /// <summary>手动打开日志窗口；Windows 使用进程控制台，Linux/macOS 使用桌面终端查看后续日志。</summary>
    /// <returns>成功时返回 true；不支持的平台、无图形桌面或没有可启动的终端时返回 false。</returns>
    /// <exception cref="Win32Exception">Windows 无法创建控制台。</exception>
    /// <remarks>
    /// 可在按钮、菜单或启动代码中调用。只显示后续日志，不回放历史日志。
    /// Windows 新建控制台时切换标准输出及错误输出；Unix 只切换 ScaffoldConsoleLogger 输出。
    /// Unix 使用用户私有临时日志文件，应用正常退出或再次打开窗口时清理；异常终止可能留下临时文件。
    /// 临时文件保存本次窗口会话的日志，请勿将此窗口作为长期运行的滚动文件日志替代品。
    /// Unix 打开终端最多等待五秒以确认就绪，调用方应避免在需要即时响应的 UI 事件中同步等待。
    /// 不影响 NLog 等文件日志。窗口关闭后，Unix 日志恢复输出到原标准输出。
    /// 已有控制台时保持标准流不变。不要在其他线程正在输出日志时调用。
    /// </remarks>
    public static bool OpenConsole() {
        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()) {
            lock (SyncLock) {
                if (_unixTerminal?.IsOpen == true) return true;
                _unixTerminal?.Dispose();
                _unixTerminal = UnixLogTerminal.TryOpen();
                return _unixTerminal is not null;
            }
        }
        if (!OperatingSystem.IsWindows()) return false;

        lock (SyncLock) {
            if (_consoleOpened || GetConsoleWindow() != IntPtr.Zero) return true;

            if (!AllocConsole()) {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "无法为当前应用创建日志控制台。");
            }

            // WinExe 的标准流可能已被缓存为空；显式打开 CONOUT$，也兼容从 IDE 管道切换的情况。
            Console.OutputEncoding = new UTF8Encoding(false);
            var output = CreateConsoleWriter();
            Console.SetOut(output);
            Console.SetError(output);
            Colorful.Console.SetOut(output);
            Colorful.Console.SetError(output);
            _consoleOpened = true;
            return true;
        }
    }

    private static StreamWriter CreateConsoleWriter() {
        var stream = new FileStream("CONOUT$", FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
        return new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
    }

    private static Ide DetectIde() {
        var snapshot = CreateToolhelp32Snapshot(0x00000002, 0);
        if (snapshot == new IntPtr(-1)) return Ide.Unknown;

        try {
            var processes = new Dictionary<uint, (uint ParentId, string Name)>();
            var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
            if (!Process32First(snapshot, ref entry)) return Ide.Unknown;
            do {
                processes[entry.ProcessId] = (entry.ParentProcessId, entry.ExeFile);
            } while (Process32Next(snapshot, ref entry));

            var processId = (uint)Environment.ProcessId;
            var visited = new HashSet<uint>();
            while (visited.Add(processId) && processes.TryGetValue(processId, out var process)) {
                var name = Path.GetFileNameWithoutExtension(process.Name);
                if (name.Equals("rider64", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("rider", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("JetBrains.Rider", StringComparison.OrdinalIgnoreCase)) {
                    return Ide.Rider;
                }
                if (name.Equals("devenv", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("VsDebugConsole", StringComparison.OrdinalIgnoreCase)) {
                    return Ide.VisualStudio;
                }
                processId = process.ParentId;
            }
        }
        finally {
            CloseHandle(snapshot);
        }

        return Ide.Unknown;
    }

    private static Ide DetectUnixIde() {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS()) return Ide.Unknown;
        try {
            var startInfo = new ProcessStartInfo("/bin/ps") {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
            };
            startInfo.ArgumentList.Add("-axo");
            startInfo.ArgumentList.Add("pid=,ppid=,comm=");
            using var process = Process.Start(startInfo);
            if (process is null) return Ide.Unknown;
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(2000)) {
                process.Kill();
                return Ide.Unknown;
            }
            if (process.ExitCode != 0) return Ide.Unknown;
            var processes = new Dictionary<int, (int Parent, string Name)>();
            foreach (var line in output.GetAwaiter().GetResult().Split('\n')) {
                var fields = line.Trim().Split((char[]?)null, 3, StringSplitOptions.RemoveEmptyEntries);
                if (fields.Length == 3 && int.TryParse(fields[0], out var processId) &&
                    int.TryParse(fields[1], out var parentId))
                    processes[processId] = (parentId, fields[2]);
            }
            var current = Environment.ProcessId;
            var visited = new HashSet<int>();
            while (visited.Add(current) && processes.TryGetValue(current, out var entry)) {
                var name = Path.GetFileName(entry.Name);
                if (name.Equals("rider", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("rider.sh", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("JetBrains.Rider", StringComparison.OrdinalIgnoreCase))
                    return Ide.Rider;
                current = entry.Parent;
            }
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or InvalidOperationException) {
            // 环境禁止查询进程时退回纯文本，不阻止应用启动。
        }
        return Ide.Unknown;
    }

    [DllImport("libc", EntryPoint = "lseek", SetLastError = true)]
    private static extern long Seek(int descriptor, long offset, int origin);

    private enum Ide { Unknown, VisualStudio, Rider }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry {
        public uint Size;
        public uint Usage;
        public uint ProcessId;
        public UIntPtr DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public uint ParentProcessId;
        public int PriorityClassBase;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string ExeFile;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllocConsole();

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetStdHandle(int standardHandle);

    [DllImport("kernel32.dll")]
    private static extern uint GetFileType(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

    [DllImport("kernel32.dll", EntryPoint = "Process32FirstW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32First(IntPtr snapshot, ref ProcessEntry entry);

    [DllImport("kernel32.dll", EntryPoint = "Process32NextW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32Next(IntPtr snapshot, ref ProcessEntry entry);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}