using Microsoft.Extensions.Logging;

namespace Scaffold.TaskManagementCenter;

/// <summary>集中定义任务日志。以 TaskId 关联同一计划，重复计划只在单轮失败时追加记录。</summary>
internal static class TaskLog {
    /// <summary>一次取消仅告警一次，保留任务 ID、已等待时间和最近轮次，便于排查卡住的驱动或清理操作。</summary>
    /// <param name="logger">中心使用的日志器。</param>
    /// <param name="snapshot">到达告警期限时的任务快照。</param>
    /// <param name="delay">已达到的取消等待期限。</param>
    internal static void CancellationDelayed(ILogger logger, TaskSnapshot snapshot, TimeSpan delay) =>
        Write(() => logger.LogWarning("任务 {TaskId} 请求取消 {Delay} 后仍未退出，执行次数 {RunCount}，继续等待收尾。",
            snapshot.Id, delay, snapshot.RunCount));

    /// <summary>活动计划数量首次到达配置阈值时告警，避免超过阈值后每次登记都写一条日志。</summary>
    /// <param name="logger">任务中心日志器。</param>
    /// <param name="count">当前占用的计划数量，包含正在登记的任务。</param>
    internal static void CapacityReached(ILogger logger, int count) =>
        Write(() => logger.LogWarning("任务中心活动计划数已达到告警阈值 {ActiveCount}。", count));

    /// <summary>执行器接受登记后记录任务 ID 和规则类型，避免输出完整规则及其业务回调。</summary>
    /// <param name="logger">中心共用的分类日志器。</param>
    /// <param name="id">活动任务的业务 ID。</param>
    /// <param name="schedule">登记成功的时间规则，日志只取类型名。</param>
    internal static void Registered(ILogger logger, string id, TaskSchedule schedule) =>
        Write(() => logger.LogInformation("任务 {TaskId} 已登记，计划类型 {ScheduleType}。", id, schedule.GetType().Name));

    /// <summary>记录本轮内即将重试的通信错误。只有本轮最终失败才写入句柄失败次数。</summary>
    /// <param name="logger">中心日志器。</param>
    /// <param name="id">发生通信异常的业务 ID。</param>
    /// <param name="retry">本轮将发起的额外尝试序号，从一开始。</param>
    /// <param name="delay">再次调用业务之前的等待时间。</param>
    /// <param name="error">触发重试的原始异常。</param>
    internal static void RetryScheduled(ILogger logger, string id, int retry, TimeSpan delay, Exception error) =>
        Write(() => logger.LogWarning(error, "任务 {TaskId} 通信异常，等待 {Delay} 后进行第 {Retry} 次重试。", id, delay, retry));

    /// <summary>业务尚未执行，设备申请已被拒绝或超过期限。与设备通信异常分开记录。</summary>
    /// <param name="logger">任务中心的日志器。</param>
    /// <param name="id">分发失败的业务 ID。</param>
    /// <param name="error">循环等待、等待名额耗尽或设备申请超时产生的异常。</param>
    internal static void DispatchFailed(ILogger logger, string id, Exception error) =>
        Write(() => logger.LogError(error, "任务 {TaskId} 在进入业务之前分发失败。", id));

    /// <summary>在每轮失败后立即记录异常，允许继续执行的计划也能定位出错轮次。</summary>
    /// <param name="logger">任务中心的分类日志器。</param>
    /// <param name="snapshot">本轮结束时的任务快照，RunCount 包含刚退出的这一轮。</param>
    /// <param name="error">本轮业务抛出的异常，包含原始堆栈和内部异常。</param>
    internal static void RunFailed(ILogger logger, TaskSnapshot snapshot, Exception error) =>
        Write(() => logger.LogError(error, "任务 {TaskId} 第 {RunCount} 轮执行失败。", snapshot.Id, snapshot.RunCount));

    /// <summary>每条计划只写一次结束记录。单轮已经记录过的异常不再重复输出堆栈。</summary>
    /// <param name="logger">任务中心的分类日志器。</param>
    /// <param name="snapshot">最终状态及累计执行、失败次数。</param>
    /// <param name="error">尚未记录的登记或调度异常。已记录过的业务失败以及正常结束时传 null。</param>
    internal static void Finished(ILogger logger, TaskSnapshot snapshot, Exception? error) => Write(() => {
        var level = error is not null ? LogLevel.Error
            : snapshot.State == ScheduledTaskState.Skipped ? LogLevel.Warning : LogLevel.Information;
        logger.Log(level, error, "任务 {TaskId} 已结束，状态 {State}，执行 {RunCount} 次，失败 {FailureCount} 次。",
            snapshot.Id, snapshot.State, snapshot.RunCount, snapshot.FailureCount);
    });

    /// <summary>取消回调的错误单独记录，不计入业务失败次数。</summary>
    /// <param name="logger">任务中心的分类日志器。</param>
    /// <param name="id">请求取消的任务 ID。</param>
    /// <param name="error">等待令牌取消回调时捕获的异常。</param>
    internal static void CancellationFailed(ILogger logger, string id, Exception error) =>
        Write(() => logger.LogError(error, "任务 {TaskId} 的取消回调失败。", id));

    /// <summary>巡检失败只影响本次检查，保留后续重试机会。</summary>
    /// <param name="logger">巡检服务的分类日志器。</param>
    /// <param name="id">当前检查的任务 ID。</param>
    /// <param name="error">计算触发时间或读取调度器时捕获的异常。</param>
    internal static void InspectionFailed(ILogger logger, string id, Exception error) =>
        Write(() => logger.LogWarning(error, "巡检 Quartz 任务 {TaskId} 失败，稍后重试。", id));

    /// <summary>清理超过句柄等待上限，交由原操作串行完成。</summary>
    /// <param name="logger">任务中心日志器。</param>
    /// <param name="id">超时的业务 ID。</param>
    /// <param name="error">清理等待期限错误。</param>
    internal static void CleanupDelayed(ILogger logger, string id, Exception error) =>
        Write(() => logger.LogWarning(error, "任务 {TaskId} 清理超过期限，已结束句柄等待。", id));

    /// <summary>作业删除失败单独记录，保留原始业务异常。</summary>
    /// <param name="logger">任务中心的分类日志器。</param>
    /// <param name="id">正在清理的任务 ID。</param>
    /// <param name="attempt">从 1 开始的清理尝试序号。</param>
    /// <param name="error">本次清理失败原因。</param>
    internal static void CleanupFailed(ILogger logger, string id, int attempt, Exception error) =>
        Write(() => logger.LogWarning(error, "清理 Quartz 任务 {TaskId} 第 {Attempt} 次失败。", id, attempt));

    /// <summary>外部日志提供程序写入失败时仍须完成业务收尾、释放 ID 并唤醒等待者。</summary>
    /// <param name="write">一次日志写入操作，在任务状态锁之外调用。</param>
    private static void Write(Action write) {
        try { write(); }
        catch (Exception error) {
            // 写入失败时避免再次调用同一个日志提供程序。
            System.Diagnostics.Debug.WriteLine($"任务日志写入失败：{error.Message}");
        }
    }
}
