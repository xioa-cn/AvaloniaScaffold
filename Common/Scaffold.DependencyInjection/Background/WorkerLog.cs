using Microsoft.Extensions.Logging;

namespace Scaffold.DependencyInjection.Background;

/// <summary>隔离队列和通知消费者的日志故障。保留原来的日志分类、级别和结构化参数。</summary>
internal static class WorkerLog {
    /// <summary>提供程序写入失败时跳过本条日志，让工作线程继续处理下一项，避免再次调用故障提供程序。</summary>
    /// <param name="write">一次日志写入。仅包装日志调用，不能包含业务、清理或队列操作。</param>
    internal static void TryWrite(Action write) {
        try { write(); }
        catch (Exception error) when (error is not (OutOfMemoryException or AccessViolationException)) {
            System.Diagnostics.Debug.WriteLine($"调度执行器日志写入失败：{error.Message}");
        }
    }
}
