using Scaffold.DependencyInjection.Background;

namespace Scaffold.TaskManagementCenter;

/// <summary>负责 Once 和 Daily 的规则合并、定点队列登记以及通知分组。队列处理迟到、失败通知和跨日重排。</summary>
/// <param name="queue">Host 已配置的定点队列，保留原有并发和通知缓冲策略。</param>
internal sealed class ScheduledTaskExecutor(IScheduledTimeWork queue) {
    /// <summary>把计划级参数合并到快照中的定点选项，让句柄显示实际生效的超时与失败策略。</summary>
    /// <param name="schedule">调用方传入的规则。顶层参数优先，未指定时沿用底层选项。</param>
    /// <returns>实际生效的规则。只在需要覆盖字段时复制记录，不改变调用方复用的选项。</returns>
    internal static TaskSchedule Normalize(TaskSchedule schedule) {
        if (schedule is TaskSchedule.Once once && once.RunTimeout is { } timeout) {
            schedule = once with { Options = (once.Options ?? new OnceWorkOptions()) with { RunTimeout = timeout } };
        } else if (schedule is TaskSchedule.Daily daily && (daily.RunTimeout.HasValue || daily.MaxConsecutiveFailures.HasValue)) {
            var options = daily.Options ?? new DailyWorkOptions();
            schedule = daily with { Options = options with {
                RunTimeout = daily.RunTimeout ?? options.RunTimeout,
                MaxConsecutiveFailures = daily.MaxConsecutiveFailures ?? options.MaxConsecutiveFailures
            } };
        }

        return schedule;
    }

    /// <summary>判断定点计划是否会产生业务通知，供登记表决定是否跟踪模块通知的生命周期。</summary>
    /// <param name="schedule">已经合并参数的规则，非定点计划也可直接传入。</param>
    /// <returns>配置了同步或异步的失败、跳过回调时返回 true。</returns>
    internal static bool HasNotifications(TaskSchedule schedule) => schedule switch {
        TaskSchedule.Once { Options: { } o } => o.OnFailure is not null || o.OnFailureAsync is not null
            || o.OnSkipped is not null || o.OnSkippedAsync is not null,
        TaskSchedule.Daily { Options: { } o } => o.OnFailure is not null || o.OnFailureAsync is not null
            || o.OnSkipped is not null || o.OnSkippedAsync is not null,
        _ => false
    };

    /// <summary>定点队列成功接收计划后，将原始完成任务交给句柄，以便暂停或恢复指定登记。</summary>
    /// <param name="entry">已预留业务 ID 的句柄。每日计划通过它上报实际排期和跳过次数。</param>
    /// <param name="schedule">已经合并公共参数的 Once 或 Daily 规则。</param>
    /// <param name="notifications">本模块本次登记的通知分组，只传给执行器，不让快照持有它。</param>
    /// <returns>整条定点计划的完成任务。单次计划保留原始 OnceWorkResult，方便区分正常结束与迟到跳过。</returns>
    internal Task Register(ManagedTask entry, TaskSchedule schedule, ScheduledNotificationGroup? notifications) {
        // 中心登记的五种计划都由 ManagedTask 执行单轮超时。只清除提交给队列的副本中的期限，
        // 避免同一轮启动两套计时器。直接使用 IScheduledTimeWork 的业务仍由底层队列控制超时。
        Task lifetime;
        switch (schedule) {
            case TaskSchedule.Once once:
                var single = once.Options ?? new OnceWorkOptions();
                if (single.RunTimeout.HasValue || notifications is not null)
                    single = single with { RunTimeout = null, NotificationGroup = notifications ?? single.NotificationGroup };
                lifetime = queue.ScheduleOnceAsync(once.At, entry.QueueWork, entry.Token, single);
                break;
            case TaskSchedule.Daily daily:
                var repeating = daily.Options ?? new DailyWorkOptions();
                if (repeating.RunTimeout.HasValue || notifications is not null)
                    repeating = repeating with { RunTimeout = null, NotificationGroup = notifications ?? repeating.NotificationGroup };
                lifetime = queue.ScheduleDailyAsync(daily.At, entry.QueueWork, entry.Token, repeating,
                    entry.ReportNextRun, entry.RecordDailySkip);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(schedule));
        }
        entry.AttachQueue(queue, lifetime);
        return lifetime;
    }
}
