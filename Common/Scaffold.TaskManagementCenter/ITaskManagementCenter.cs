using Quartz;
using Scaffold.DependencyInjection.Background;

namespace Scaffold.TaskManagementCenter;

/// <summary>一个 Host 内的任务入口。任务 ID 区分大小写，建议使用“模块名.业务名”。</summary>
public interface ITaskManagementCenter {
    /// <summary>登记并启用计划。返回只表示已交给调度器，工作是否完成请看句柄的 Completion。</summary>
    /// <param name="id">活动任务的唯一标识。上一份计划结束后可以重新使用。</param>
    /// <param name="schedule">决定执行时间和执行器的规则。</param>
    /// <param name="work">每次触发执行的工作。应等待业务完成，并把令牌传给内部的异步操作。</param>
    /// <param name="cancellationToken">控制整个计划的生命周期。取消后停止后续触发并通知运行中的工作退出。</param>
    /// <returns>可查询、取消和等待的任务句柄。登记失败直接抛出异常。</returns>
    Task<ITaskHandle> ScheduleAsync(string id, TaskSchedule schedule, Func<CancellationToken, Task> work,
        CancellationToken cancellationToken = default);

    /// <summary>复用已有的 Quartz 作业。每轮在根容器创建独立作用域，执行结束后释放。</summary>
    /// <typeparam name="TJob">已在根容器按具体类型登记的 IJob，建议使用 Scoped 或 Transient。</typeparam>
    /// <param name="id">任务 ID，同时用作 Quartz JobKey 的名称。</param>
    /// <param name="schedule">支持 Cron 和 Interval。触发器及并发策略由中心管理。</param>
    /// <param name="cancellationToken">取消整条计划的令牌。</param>
    /// <returns>与委托任务相同的管理句柄。执行上下文的 JobDetail 指向中心的分发作业。</returns>
    Task<ITaskHandle> ScheduleAsync<TJob>(string id, TaskSchedule schedule, CancellationToken cancellationToken = default)
        where TJob : class, IJob;

    /// <summary>按 ID 查找活动任务。找不到或已经结束时返回 null。</summary>
    ITaskHandle? Find(string id);

    /// <summary>获取所有等待、运行或取消中的任务快照。已结束的任务从活动列表移除。</summary>
    IReadOnlyList<TaskSnapshot> GetActive();

    /// <summary>按 ID 请求取消，不阻塞等待。任务不存在或已经在取消时返回 false。</summary>
    bool Cancel(string id);
}

/// <summary>计划结束后仍可读取结果。句柄不需要 Dispose，任务中心负责清理调度资源。</summary>
public interface ITaskHandle {
    /// <summary>当前状态及执行统计。重复任务每轮结束后重新进入等待状态。</summary>
    TaskSnapshot Snapshot { get; }

    /// <summary>整个计划结束后返回最终快照。业务异常记录在 LastError，取消和跳过也通过状态区分。</summary>
    Task<TaskSnapshot> Completion { get; }

    /// <summary>只取消这次登记，即使以后复用相同 ID 也不会取消新任务。不能在任务内部等待自身结束。</summary>
    bool Cancel();
}

/// <summary>Waiting 是已登记并等待执行，Cancelling 表示已请求退出但工作还未结束。</summary>
public enum ScheduledTaskState { Waiting, Running, Cancelling, Succeeded, Failed, Cancelled, Skipped }

/// <summary>同一时刻的只读状态。时间为 UTC，RunCount 包含正在执行的一轮，LastError 保留最近一次失败原因。</summary>
public sealed record TaskSnapshot(string Id, TaskSchedule Schedule, ScheduledTaskState State,
    DateTimeOffset RegisteredAt, DateTimeOffset? LastStartedAt = null, DateTimeOffset? LastFinishedAt = null,
    long RunCount = 0, long FailureCount = 0, Exception? LastError = null);

/// <summary>只选择调度规则，业务委托始终使用相同签名。每个重复计划内的工作不会并发执行。</summary>
public abstract record TaskSchedule {
    private TaskSchedule() { }

    /// <summary>立即交给应用的后台队列，按优先级执行一次。</summary>
    public sealed record Background(WorkPriority Priority = WorkPriority.Normal) : TaskSchedule;

    /// <summary>在绝对时间执行一次。可配置迟到跳过、运行超时和失败通知。</summary>
    public sealed record Once(DateTimeOffset At, OnceWorkOptions? Options = null) : TaskSchedule;

    /// <summary>按本地日历每天执行。时区、夏令时、迟到策略和失败是否停止由 Options 控制。</summary>
    public sealed record Daily(TimeOnly At, DailyWorkOptions? Options = null) : TaskSchedule;

    /// <summary>Quartz 日历计划，表达式包含秒位。默认使用系统时区，失败后默认保留后续触发。</summary>
    public sealed record Cron(string Expression, TimeZoneInfo? TimeZone = null, bool StopOnFailure = false) : TaskSchedule;

    /// <summary>Quartz 固定间隔计划。默认立即执行并持续重复，Count 是包含首次在内的总次数。</summary>
    public sealed record Interval(TimeSpan Every, int? Count = null, DateTimeOffset? StartAt = null,
        bool StopOnFailure = false) : TaskSchedule;
}
