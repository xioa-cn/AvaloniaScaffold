using Scaffold.Logger.LogModels;

namespace Scaffold.Logger.Debug;

/// <summary>
/// 管理日志等级及其控制台颜色，并提供带颜色的文本输出扩展。
/// </summary>
/// <remarks>
/// 等级以数值为唯一键，英文名称按序号忽略大小写比较，中文名称按序号比较。
/// 注册和查询均复制等级对象，避免外部修改影响注册表；调用方不得在注册期间并发修改输入对象。
/// 输出锁仅协调本类的 WriteLine 调用，无法约束其他代码直接操作 Console。
/// </remarks>
public static class LoggerLevelConsoleColor
{
    private const string AnsiReset = "\x1B[0m";
    private static readonly (ConsoleColor ConsoleColor, string AnsiCode) DefaultColor = (ConsoleColor.Gray, "\x1B[37m");
    private static readonly Lock SyncLock = new();
    private static readonly Lock OutputLock = new();

    // 等级和颜色存储在同一条记录中，避免两份字典的键集合失去同步。
    private static readonly Dictionary<int, (CustomLoggerLevel Level, ConsoleColor ConsoleColor, string AnsiCode)> LevelRegistry = new();

    static LoggerLevelConsoleColor()
    {
        Register(CustomLoggerLevel.FromEnum(LoggerLevel.Trace), ConsoleColor.Gray, "\x1B[37m");
        Register(CustomLoggerLevel.FromEnum(LoggerLevel.Debug), ConsoleColor.Cyan, "\x1B[96m");
        Register(CustomLoggerLevel.FromEnum(LoggerLevel.Info), ConsoleColor.White, "\x1B[97m");
        Register(CustomLoggerLevel.FromEnum(LoggerLevel.Warn), ConsoleColor.Yellow, "\x1B[93m");
        Register(CustomLoggerLevel.FromEnum(LoggerLevel.Error), ConsoleColor.Red, "\x1B[91m");
        Register(CustomLoggerLevel.FromEnum(LoggerLevel.Fatal), ConsoleColor.DarkRed, "\x1B[31m");
    }

    /// <summary>
    /// 注册日志等级及其颜色。已有数值、英文名称或中文名称不允许重复注册。
    /// </summary>
    /// <param name="level">待注册等级；保存其副本，不持有调用方对象。</param>
    /// <param name="consoleColor">有效的控制台前景色枚举值。</param>
    /// <param name="ansiCode">一个或多个 ESC[数字;数字m 形式的 SGR 序列，例如 \x1B[31m。</param>
    /// <exception cref="ArgumentNullException">level 为 null。</exception>
    /// <exception cref="ArgumentException">名称为空、包含首尾空白，或 ANSI 序列格式不符合约定。</exception>
    /// <exception cref="ArgumentOutOfRangeException">consoleColor 不是已定义的枚举值。</exception>
    /// <exception cref="InvalidOperationException">等级数值、英文名称或中文名称已存在。</exception>
    /// <remarks>仅校验 SGR 语法，不保证终端支持各参数，也不强制 ANSI 样式与 consoleColor 完全一致。</remarks>
    public static void Register(CustomLoggerLevel level, ConsoleColor consoleColor, string ansiCode)
    {
        ArgumentNullException.ThrowIfNull(level);
        var snapshot = CopyLevel(level);
        ValidateName(snapshot.Name, nameof(level));
        ValidateName(snapshot.ChineseName, nameof(level));
        if (!Enum.IsDefined(consoleColor))
            throw new ArgumentOutOfRangeException(nameof(consoleColor), consoleColor, "控制台颜色必须是已定义的枚举值。");
        if (!IsSgrSequence(ansiCode))
            throw new ArgumentException("ANSI 样式必须由一个或多个 ESC[数字;数字m 形式的 SGR 序列组成。", nameof(ansiCode));

        lock (SyncLock)
        {
            if (LevelRegistry.ContainsKey(snapshot.Value))
                throw new InvalidOperationException($"等级数值 {snapshot.Value} 已存在。");
            if (LevelRegistry.Values.Any(entry => string.Equals(entry.Level.Name, snapshot.Name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"等级英文名称 {snapshot.Name} 已存在（忽略大小写）。");
            if (LevelRegistry.Values.Any(entry => string.Equals(entry.Level.ChineseName, snapshot.ChineseName, StringComparison.Ordinal)))
                throw new InvalidOperationException($"等级中文名称 {snapshot.ChineseName} 已存在。");

            LevelRegistry.Add(snapshot.Value, (snapshot, consoleColor, ansiCode));
        }
    }

    /// <summary>按数值移除等级及颜色；允许移除内置等级。不存在时返回 false。</summary>
    public static bool Remove(int value)
    {
        lock (SyncLock)
        {
            return LevelRegistry.Remove(value);
        }
    }

    /// <summary>按数值查询等级，返回独立副本；未注册时返回 null。</summary>
    public static CustomLoggerLevel? GetLevel(int value)
    {
        lock (SyncLock)
        {
            return LevelRegistry.TryGetValue(value, out var entry) ? CopyLevel(entry.Level) : null;
        }
    }

    /// <summary>按英文名称查询（序号比较，忽略大小写），返回独立副本；空名称或未注册时返回 null。</summary>
    public static CustomLoggerLevel? GetLevel(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        lock (SyncLock)
        {
            foreach (var entry in LevelRegistry.Values)
            {
                if (string.Equals(entry.Level.Name, name, StringComparison.OrdinalIgnoreCase))
                    return CopyLevel(entry.Level);
            }
            return null;
        }
    }

    /// <summary>按中文名称查询（序号精确比较），返回独立副本；空名称或未注册时返回 null。</summary>
    public static CustomLoggerLevel? GetLevelByChinese(string chineseName)
    {
        if (string.IsNullOrWhiteSpace(chineseName)) return null;
        lock (SyncLock)
        {
            foreach (var entry in LevelRegistry.Values)
            {
                if (string.Equals(entry.Level.ChineseName, chineseName, StringComparison.Ordinal))
                    return CopyLevel(entry.Level);
            }
            return null;
        }
    }

    /// <summary>按枚举数值查询已注册等级，返回独立副本；不存在时返回 null。</summary>
    public static CustomLoggerLevel? GetLevel(LoggerLevel level) => GetLevel((int)level);

    /// <summary>获取按数值升序排列的只读快照；集合中的等级也是副本，修改它们不影响注册表。</summary>
    public static IReadOnlyList<CustomLoggerLevel> GetAllLevels()
    {
        lock (SyncLock)
        {
            return LevelRegistry.Values.OrderBy(entry => entry.Level.Value)
                .Select(entry => CopyLevel(entry.Level)).ToList().AsReadOnly();
        }
    }

    /// <summary>获取枚举等级的颜色；未注册时返回默认灰色。</summary>
    public static (ConsoleColor ConsoleColor, string AnsiCode) GetColor(LoggerLevel level) => GetColor((int)level);

    /// <summary>按等级数值获取颜色；等级为 null 或未注册时返回默认灰色。</summary>
    public static (ConsoleColor ConsoleColor, string AnsiCode) GetColor(CustomLoggerLevel? level)
        => level is null ? DefaultColor : GetColor(level.Value);

    /// <summary>按数值获取控制台颜色及 ANSI 样式；未注册时返回默认灰色。</summary>
    public static (ConsoleColor ConsoleColor, string AnsiCode) GetColor(int value)
    {
        lock (SyncLock)
        {
            return LevelRegistry.TryGetValue(value, out var entry)
                ? (entry.ConsoleColor, entry.AnsiCode)
                : DefaultColor;
        }
    }

    /// <summary>包装 ANSI 样式；null 消息视为空字符串，末尾重置全部样式而非恢复外层样式。</summary>
    /// <remarks>仅生成文本，不启用或检测终端 ANSI 支持，也不转义消息中已有的控制序列。</remarks>
    public static string WrapAnsi(this LoggerLevel level, string? msg)
        => $"{GetColor(level).AnsiCode}{msg}{AnsiReset}";

    /// <summary>包装 ANSI 样式；null 等级使用默认灰色，null 消息视为空字符串，末尾重置全部样式。</summary>
    /// <remarks>仅生成文本，不启用或检测终端 ANSI 支持，也不转义消息中已有的控制序列。</remarks>
    public static string WrapAnsi(this CustomLoggerLevel? level, string? msg)
        => $"{GetColor(level).AnsiCode}{msg}{AnsiReset}";

    /// <summary>以等级颜色输出一行并恢复原前景色；重定向时输出纯文本，null 消息输出空行。</summary>
    public static void WriteLine(this LoggerLevel level, string? msg)
        => WriteLineCore(GetColor(level).ConsoleColor, msg);

    /// <summary>以等级颜色输出一行；null 等级使用默认灰色，其他行为与枚举重载一致。</summary>
    public static void WriteLine(this CustomLoggerLevel? level, string? msg)
        => WriteLineCore(GetColor(level).ConsoleColor, msg);

    private static void WriteLineCore(ConsoleColor color, string? message)
    {
        // 不持有注册表锁执行 I/O，避免慢速输出阻塞等级查询和注册。
        lock (OutputLock)
        {
            if (Console.IsOutputRedirected)
            {
                Console.WriteLine(message);
                return;
            }

            var originalColor = Console.ForegroundColor;
            try
            {
                Console.ForegroundColor = color;
                Console.WriteLine(message);
            }
            finally
            {
                // 输出失败时仍尝试恢复颜色；不吞掉控制台 I/O 异常。
                Console.ForegroundColor = originalColor;
            }
        }
    }

    private static CustomLoggerLevel CopyLevel(CustomLoggerLevel level)
        => new() { Value = level.Value, Name = level.Name, ChineseName = level.ChineseName };

    private static void ValidateName(string name, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(name) || !string.Equals(name, name.Trim(), StringComparison.Ordinal))
            throw new ArgumentException("等级英文名称和中文名称均不能为空或包含首尾空白。", parameterName);
    }

    private static bool IsSgrSequence(string? ansiCode)
    {
        if (string.IsNullOrEmpty(ansiCode)) return false;

        // 只允许 SGR 序列，拒绝普通文本以及清屏、移动光标等其他终端控制指令。
        var position = 0;
        while (position < ansiCode.Length)
        {
            if (ansiCode[position++] != '\x1B' || position >= ansiCode.Length || ansiCode[position++] != '[')
                return false;
            while (position < ansiCode.Length && (char.IsAsciiDigit(ansiCode[position]) || ansiCode[position] == ';'))
                position++;
            if (position >= ansiCode.Length || ansiCode[position++] != 'm')
                return false;
        }
        return true;
    }
}
