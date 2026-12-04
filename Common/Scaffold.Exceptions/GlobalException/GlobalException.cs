using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using Scaffold.Common.Utils.LoggerUtils;

namespace Scaffold.Exceptions.GlobalException;

/// <summary>监听 Avalonia UI 调度器的未处理异常，并为 UI 和后台任务提供统一的异常记录入口。</summary>
public static class GlobalException {
    /// <summary>在应用的 UI 调度器上注册异常回调；重复调用不会重复记录同一事件。</summary>
    /// <param name="application">已完成框架设置、拥有目标调度器的应用实例。</param>
    /// <exception cref="ArgumentNullException"><paramref name="application"/> 为 null。</exception>
    /// <exception cref="InvalidOperationException">调用线程不是该调度器所属的线程。</exception>
    public static void TryGlobalAvalonia(this Application application) {
        ArgumentNullException.ThrowIfNull(application);
        var dispatcher = application.Dispatcher;
        dispatcher.VerifyAccess();
        // 只移除自己的旧订阅，保留业务模块注册的其他异常处理器。
        dispatcher.UnhandledException -= OnDispatcherException;
        dispatcher.UnhandledException += OnDispatcherException;
    }

    /// <summary>记录 UI 回调抛出的异常，不修改 Handled，让调度器和其他订阅者按原有策略处理。</summary>
    /// <param name="sender">触发事件的调度器。</param>
    /// <param name="args">包含原始异常及其处理状态的事件参数。</param>
    private static void OnDispatcherException(object? sender, DispatcherUnhandledExceptionEventArgs args) =>
        Report("Avalonia.Dispatcher", args.Exception);

    /// <summary>优先通过应用日志记录原始异常；日志不可用或写入抛错时，尝试输出到标准错误流。</summary>
    /// <param name="source">异常来源标识，写入结构化日志字段 ExceptionSource，以区分 UI 与任务异常。</param>
    /// <param name="exception">要记录的异常对象，而非仅记录消息，以保留堆栈及内部异常。</param>
    internal static void Report(string source, Exception exception) {
        try {
            if (DiILoggerFactory.StartupLogger is { } logger) {
                logger.LogError(exception, "未处理异常，来源：{ExceptionSource}", source);
                return;
            }
        } catch (Exception) {
            // 日志提供程序自身可能抛错，改走下方独立的标准错误流，不再调用该提供程序。
        }
        try {
            Console.Error.WriteLine($"[{source}] {exception}");
        } catch (Exception) {
            // 最后一个输出渠道也不可用时，不让写日志产生的异常掩盖原始异常。
        }
    }
}