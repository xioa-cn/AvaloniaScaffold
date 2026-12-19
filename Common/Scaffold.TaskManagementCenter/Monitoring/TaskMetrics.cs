namespace Scaffold.TaskManagementCenter;

/// <summary>计算一次登记的轮次和耗时指标。由 ManagedTask 在句柄锁内调用，每次只发布一份完整的新快照。</summary>
/// <remarks>同一登记的业务不会重叠。进入业务时增加执行次数，退出时才计入耗时，排队和跳过不计时。</remarks>
internal sealed class TaskMetrics {
    /// <summary>已结束轮次的累计耗时。使用宽整数避免长期累加溢出，计算平均值时只取整一次。</summary>
    private Int128 _durationTicks;

    /// <summary>开始执行一轮业务，保留上轮已经完成的耗时和结果，供运行中的界面查看。</summary>
    /// <param name="current">即将进入本轮业务的快照。</param>
    /// <param name="startedAt">实际开始时间，使用 Host 的 UTC 时钟。</param>
    /// <param name="nextRun">执行器报告的下一轮触发时间，暂停或没有后续触发时为空。</param>
    /// <returns>已计入本轮执行次数的运行中快照。</returns>
    internal static TaskSnapshot StartRun(TaskSnapshot current, DateTimeOffset startedAt, DateTimeOffset? nextRun) =>
        current with {
            State = ScheduledTaskState.Running,
            IsWaitingForMutex = false,
            NextRunTime = nextRun,
            LastStartedAt = startedAt,
            RunCount = current.RunCount + 1
        };

    /// <summary>记录一轮实际业务的退出结果。失败优先于取消，协作取消保留此前的连续失败次数。</summary>
    /// <param name="current">已计入本轮执行次数的快照，可能已收到暂停或取消请求。</param>
    /// <param name="state">业务退出后的暂时状态，整条计划的终态由执行器另行决定。</param>
    /// <param name="finishedAt">本轮退出时的 UTC 时间，供业务判断最近一次成功或故障时间。</param>
    /// <param name="duration">由单调时钟测量的本轮耗时，避免系统校时导致耗时跳变。</param>
    /// <param name="failure">本轮的业务异常或超时异常。正常退出和协作取消传空。</param>
    /// <param name="cancelled">执行器或整条计划是否已请求取消，避免把响应取消误记为通信成功。</param>
    /// <returns>同时包含本轮结果和历次累计统计的快照。</returns>
    internal TaskSnapshot FinishRun(TaskSnapshot current, ScheduledTaskState state, DateTimeOffset finishedAt,
        TimeSpan duration, Exception? failure, bool cancelled) {
        _durationTicks += duration.Ticks;
        return current with {
            State = state,
            NextRetryAt = null,
            LastFinishedAt = finishedAt,
            LastSucceededAt = failure is null && !cancelled ? finishedAt : current.LastSucceededAt,
            LastFailedAt = failure is not null ? finishedAt : current.LastFailedAt,
            LastDuration = duration,
            AverageDuration = TimeSpan.FromTicks((long)(_durationTicks / current.RunCount)),
            MaxDuration = current.MaxDuration > duration ? current.MaxDuration : duration,
            ConsecutiveFailures = failure is not null ? current.ConsecutiveFailures + 1
                : cancelled ? current.ConsecutiveFailures : 0,
            FailureCount = current.FailureCount + (failure is null ? 0 : 1),
            LastError = failure ?? current.LastError
        };
    }

    /// <summary>每日计划跳过一次后仍可继续排期，跳过不产生业务轮次或失败记录。</summary>
    /// <param name="current">定点队列确认错过本次执行时的快照。</param>
    /// <returns>已清除过期排期的快照，后续时间由定点队列重新上报。</returns>
    internal static TaskSnapshot SkipDaily(TaskSnapshot current) =>
        current with { SkippedCount = current.SkippedCount + 1, NextRunTime = null, IsWaitingForMutex = false };

    /// <summary>汇总计划级结果。执行器可能再次抛出业务轮次已记录的异常，同一异常只计一次。</summary>
    /// <param name="current">整条计划停止执行后最后一份快照。</param>
    /// <param name="schedule">已去除业务通知回调、可以存入历史的规则。</param>
    /// <param name="state">执行器报告的终态。清理失败会将终态修正为失败，仍保留原始跳过次数。</param>
    /// <param name="error">导致整条计划结束的异常，包括进入业务前发生的调度错误。</param>
    /// <param name="newFailure">本次是否新增失败记录，调用方据此避免重复写错误日志。</param>
    /// <returns>供历史、订阅和句柄完成信号共用的最终快照。</returns>
    internal static TaskSnapshot FinishPlan(TaskSnapshot current, TaskSchedule schedule, ScheduledTaskState state,
        Exception? error, out bool newFailure) {
        newFailure = error is not null && !ReferenceEquals(error, current.LastError);
        return current with {
            Schedule = schedule,
            State = current.CleanupError is null ? state : ScheduledTaskState.Failed,
            NextRunTime = null,
            IsWaitingForMutex = false,
            SkippedCount = current.SkippedCount + (state == ScheduledTaskState.Skipped ? 1 : 0),
            LastError = error ?? current.LastError,
            FailureCount = current.FailureCount + (newFailure ? 1 : 0)
        };
    }
}
