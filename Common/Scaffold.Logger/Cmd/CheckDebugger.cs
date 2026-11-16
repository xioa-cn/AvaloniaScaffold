using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace Scaffold.Logger.Cmd;

/// <summary>控制 Windows 日志控制台的自动初始化及手动打开，不启动独立的 cmd.exe 进程。</summary>
/// <remarks>
/// 应用应使用 WinExe，避免双击时由系统自动创建控制台。
/// IDE 检测基于当前进程的祖先进程，是尽力识别而非调试器类型的可靠鉴权。
/// 不关闭或分离控制台，避免破坏 IDE 管道及正在进行的日志输出。
/// </remarks>
public static class CheckDebugger {
    private static readonly Lock SyncLock = new();
    private static bool _consoleOpened;
    private static readonly Lazy<Ide> CurrentIde = new(() =>
        OperatingSystem.IsWindows() ? DetectIde() : Ide.Unknown);

    /// <summary>是否为 Rider 捕获的 Windows 标准输出管道；文件重定向不启用 ANSI。</summary>
    /// <remarks>祖先进程识别仅执行一次，标准输出句柄则实时检查，兼容手动开启控制台后的切换。</remarks>
    internal static bool IsRiderOutput => OperatingSystem.IsWindows() &&
        CurrentIde.Value == Ide.Rider && GetFileType(GetStdHandle(-11)) == 3;

    /// <summary>在创建日志工厂前调用：Visual Studio 启动时打开控制台，Rider 不创建额外窗口。</summary>
    /// <returns>当前是否存在独立 Windows 控制台；false 不代表 Rider 中不能输出日志。</returns>
    /// <remarks>
    /// Rider 的标准输出由 IDE 捕获，不进行重定向或重绑。
    /// 无法识别 IDE 时不弹窗，可通过 OpenConsole 手动开启。
    /// 非 Windows 平台保持原标准输出不变。
    /// </remarks>
    public static bool Initialize() {
        if (!OperatingSystem.IsWindows()) return false;

        var ide = CurrentIde.Value;
        if (ide == Ide.VisualStudio) return OpenConsole();
        return GetConsoleWindow() != IntPtr.Zero;
    }

    /// <summary>手动为当前进程打开日志控制台；重复调用不会创建多个窗口。</summary>
    /// <returns>Windows 下成功时返回 true；非 Windows 返回 false。</returns>
    /// <exception cref="Win32Exception">Windows 无法创建控制台。</exception>
    /// <remarks>
    /// 可在按钮、菜单或启动代码中调用。只显示后续日志，不回放历史日志。
    /// 新建控制台时会将后续标准输出及错误输出切换到控制台；不影响文件日志。
    /// 已有控制台时保持标准流不变。不要在其他线程正在输出日志时调用。
    /// </remarks>
    public static bool OpenConsole() {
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