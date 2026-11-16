using Microsoft.Extensions.Logging;
using Scaffold.Logger.LogModels;

namespace Scaffold.Logger.Debug;

/// <summary>为 Microsoft 日志工厂提供 Scaffold 控制台日志器。</summary>
/// <remarks>
/// 按分类名称缓存日志器，同一分类重复创建时返回同一实例。
/// 分类名称区分大小写，仅用于缓存；实际输出保持时间、等级和消息的简洁格式。
/// </remarks>
[ProviderAlias("ScaffoldConsole")]
public class ScaffoldConsoleLoggerProvider : ILoggerProvider {
    private readonly Lock _syncLock = new();
    private readonly Dictionary<string, ScaffoldConsoleLogger> _loggers = new(StringComparer.Ordinal);
    private readonly LoggerLevel _minimumLevel;
    private readonly bool _useColors;
    private bool _disposed;

    /// <summary>创建默认启用颜色、允许所有内置日志等级的提供程序。</summary>
    public ScaffoldConsoleLoggerProvider() : this(LoggerLevel.Trace) {
    }

    /// <summary>创建使用统一最低等级和颜色设置的提供程序。</summary>
    /// <param name="minimumLevel">日志器最低输出等级；日志工厂自身的过滤规则仍会生效。</param>
    /// <param name="useColors">是否启用颜色；Unix 终端及 Rider 管道使用 ANSI，普通文件重定向使用纯文本。</param>
    /// <exception cref="ArgumentOutOfRangeException">最低等级不是已定义的内置等级。</exception>
    public ScaffoldConsoleLoggerProvider(LoggerLevel minimumLevel, bool useColors = true) {
        if (!Enum.IsDefined(minimumLevel))
            throw new ArgumentOutOfRangeException(nameof(minimumLevel), minimumLevel, "最低日志等级必须是已定义的内置等级。");

        _minimumLevel = minimumLevel;
        _useColors = useColors;
    }

    /// <summary>获取指定分类的日志器；创建和释放操作通过同一把锁协调。</summary>
    /// <param name="categoryName">分类名称，允许空字符串，但不能为 null。</param>
    /// <returns>该分类对应的缓存日志器。</returns>
    /// <exception cref="ArgumentNullException">分类名称为 null。</exception>
    /// <exception cref="ObjectDisposedException">提供程序已经释放。</exception>
    public ILogger CreateLogger(string categoryName) {
        ArgumentNullException.ThrowIfNull(categoryName);

        lock (_syncLock) {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_loggers.TryGetValue(categoryName, out var logger)) {
                logger = new ScaffoldConsoleLogger(_minimumLevel, _useColors);
                _loggers.Add(categoryName, logger);
            }

            return logger;
        }
    }

    /// <summary>清空缓存并禁止继续创建日志器；允许重复调用。</summary>
    /// <remarks>
    /// 不关闭进程共享的控制台输出流。已返回的日志器不持有需释放的资源，仍可独立使用。
    /// </remarks>
    public void Dispose() {
        lock (_syncLock) {
            if (_disposed) return;

            _disposed = true;
            _loggers.Clear();
        }
    }
}