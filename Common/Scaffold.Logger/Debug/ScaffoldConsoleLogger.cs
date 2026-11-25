using System.Drawing;
using System.Globalization;
using Microsoft.Extensions.Logging;
using Scaffold.Logger.Cmd;
using Scaffold.Logger.LogModels;
using ColorConsole = Colorful.Console;

namespace Scaffold.Logger.Debug;

/// <summary>
/// 使用 Colorful.Console 输出带本地时间、固定宽度等级和消息的控制台日志。
/// </summary>
/// <remarks>
/// 输出格式为 [yyyy-MM-dd HH:mm:ss.fff] [DEBUG  ] 消息。
/// 时间显示为灰色，等级复用内置颜色配置，正文保留原前景色。
/// 不显示 EventId、分类和作用域；异常详情在消息后另起行输出。
/// 静态输出锁协调本类所有实例，不约束其他代码直接操作控制台。
/// </remarks>
public class ScaffoldConsoleLogger : ILogger {
    private static readonly Lock OutputLock = new();
    private readonly LoggerLevel _minimumLevel;
    private readonly bool _useColors;

    /// <summary>创建默认输出所有内置等级的控制台日志器。</summary>
    public ScaffoldConsoleLogger() : this(LoggerLevel.Trace) {
    }

    /// <summary>创建指定最低等级的控制台日志器。</summary>
    /// <param name="minimumLevel">最低输出等级，包含该等级。</param>
    /// <param name="useColors">是否启用颜色；Unix 终端及 Rider 管道使用 ANSI，普通文件重定向使用纯文本。</param>
    /// <exception cref="ArgumentOutOfRangeException">最低等级不是已定义的内置等级。</exception>
    public ScaffoldConsoleLogger(LoggerLevel minimumLevel, bool useColors = true) {
        if (!Enum.IsDefined(minimumLevel))
            throw new ArgumentOutOfRangeException(nameof(minimumLevel), minimumLevel, "最低日志等级必须是已定义的内置等级。");

        _minimumLevel = minimumLevel;
        _useColors = useColors;
    }

    /// <summary>输出 Microsoft 日志，通过 formatter 保留消息模板的标准格式化行为。</summary>
    /// <remarks>被过滤的日志不调用 formatter；Information、Warning、Critical 分别映射为 Info、Warn、Fatal。</remarks>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) {
        ArgumentNullException.ThrowIfNull(formatter);
        if (!IsEnabled(logLevel)) return;

        Log(logLevel.ToLoggerLevel(), formatter(state, exception), exception);
    }

    /// <summary>直接使用内置等级输出消息；空消息且无异常时不输出。</summary>
    /// <param name="level">内置日志等级。</param>
    /// <param name="message">日志正文，可以包含换行；多行正文逐行添加相同前缀。</param>
    /// <param name="exception">可选异常，输出其类型、消息、内部异常及堆栈。</param>
    public void Log(LoggerLevel level, string? message, Exception? exception = null) {
        if (!IsEnabled(level) || (string.IsNullOrEmpty(message) && exception is null)) return;

        var content = message ?? string.Empty;
        if (exception is not null)
            content = string.IsNullOrEmpty(content)
                ? exception.ToString()
                : $"{content}{Environment.NewLine}{exception}";

        var levelLabel = level.ToString().ToUpperInvariant().PadRight(7);
        var colors = LoggerLevelConsoleColor.GetColor(level);
        var levelColor = ToDrawingColor(colors.ConsoleColor);

        lock (OutputLock) {
            var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
            var prefix = $"[{timestamp}] [{levelLabel}] ";
            using var reader = new StringReader(content);
            var output = CheckDebugger.Output;

            // Unix 终端和 Rider 管道直接消费 ANSI 文本，不调用 Windows 控制台颜色接口。
            if (_useColors && CheckDebugger.UsesAnsiOutput) {
                while (reader.ReadLine() is { } line)
                    output.WriteLine($"\x1B[90m[{timestamp}]\x1B[0m {colors.AnsiCode}[{levelLabel}]\x1B[0m {line}");
                return;
            }

            if (!_useColors || output != System.Console.Out || System.Console.IsOutputRedirected || !OperatingSystem.IsWindows()) {
                while (reader.ReadLine() is { } line)
                    output.WriteLine(prefix + line);
                return;
            }

            var originalColor = ColorConsole.ForegroundColor;
            try {
                while (reader.ReadLine() is { } line) {
                    ColorConsole.Write($"[{timestamp}] ", Color.Gray);
                    ColorConsole.Write($"[{levelLabel}] ", levelColor);
                    ColorConsole.WriteLine(line, originalColor);
                }
            }
            finally {
                ColorConsole.ForegroundColor = originalColor;
            }
        }
    }

    /// <summary>判断 Microsoft 日志等级是否启用；None 和未定义的数值始终禁用。</summary>
    public bool IsEnabled(LogLevel logLevel)
        => logLevel is >= LogLevel.Trace and <= LogLevel.Critical && IsEnabled(logLevel.ToLoggerLevel());

    /// <summary>判断内置等级是否达到最低输出等级；未定义的数值始终禁用。</summary>
    public bool IsEnabled(LoggerLevel level)
        => Enum.IsDefined(level) && level >= _minimumLevel;

    /// <summary>此简洁输出格式不记录作用域，返回可安全重复释放的空作用域。</summary>
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => EmptyScope.Instance;

    private static Color ToDrawingColor(ConsoleColor color)
        => color switch {
            ConsoleColor.Black => Color.Black,
            ConsoleColor.DarkBlue => Color.FromArgb(0, 0, 128),
            ConsoleColor.DarkGreen => Color.FromArgb(0, 128, 0),
            ConsoleColor.DarkCyan => Color.FromArgb(0, 128, 128),
            ConsoleColor.DarkRed => Color.FromArgb(128, 0, 0),
            ConsoleColor.DarkMagenta => Color.FromArgb(128, 0, 128),
            ConsoleColor.DarkYellow => Color.FromArgb(128, 128, 0),
            ConsoleColor.Gray => Color.FromArgb(192, 192, 192),
            ConsoleColor.DarkGray => Color.FromArgb(128, 128, 128),
            ConsoleColor.Blue => Color.Blue,
            ConsoleColor.Green => Color.Lime,
            ConsoleColor.Cyan => Color.Cyan,
            ConsoleColor.Red => Color.Red,
            ConsoleColor.Magenta => Color.Magenta,
            ConsoleColor.Yellow => Color.Yellow,
            ConsoleColor.White => Color.White,
            _ => Color.FromArgb(192, 192, 192)
        };

    private sealed class EmptyScope : IDisposable {
        public static readonly EmptyScope Instance = new();

        public void Dispose() {
        }
    }
}