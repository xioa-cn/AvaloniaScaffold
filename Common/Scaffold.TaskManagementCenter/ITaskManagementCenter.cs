using Quartz;
using Scaffold.DependencyInjection.Background;

namespace Scaffold.TaskManagementCenter;

/// <summary>一个 Host 内的任务入口。任务 ID 区分大小写，建议使用“模块名.业务名”。</summary>
/// <remarks>
/// 根容器和模块子容器共享同一份活动列表。调用 <c>ScheduleAsync</c> 后请保存返回的句柄。
/// 等待登记只需一次 await，若还要等到计划结束，再等待 <see cref="ITaskHandle.Completion"/>。
/// 对于每天执行或不限次数的计划，通常只在停止或卸载模块时等待结束。
/// </remarks>
public interface ITaskManagementCenter {
    /// <summary>登记并启用计划。返回只表示已交给调度器，工作是否完成请看句柄的 Completion。</summary>
    /// <param name="id">活动任务的唯一标识。上一份计划结束后可以重新使用。</param>
    /// <param name="schedule">决定执行时间和执行器的规则。</param>
    /// <param name="work">
    /// 每次触发时调用一次。参数是本轮执行令牌，应传给数据库、网络请求等异步操作。
    /// 返回的 Task 应覆盖本轮全部业务，否则下一轮可能在上次启动的操作结束前开始。
    /// </param>
    /// <param name="cancellationToken">控制整个计划的生命周期。取消后停止后续触发并通知运行中的工作退出。</param>
    /// <returns>可查询、取消和等待的任务句柄。登记失败直接抛出异常。</returns>
    /// <exception cref="ArgumentException">ID 为空、时间规则无效或必填参数为 null。</exception>
    /// <exception cref="InvalidOperationException">ID 已被占用、后台队列已满或中心已停止接收任务。</exception>
    /// <exception cref="OperationCanceledException">开始登记前调用方已请求取消，或 Quartz 登记被取消。</exception>
    /// <example>
    /// <code>
    /// var plan = await center.ScheduleAsync("Station01.Read",
    ///     new TaskSchedule.Interval(TimeSpan.FromSeconds(5), Count: 3), ReadAsync);
    /// var result = await plan.Completion;
    /// Console.WriteLine($"执行 {result.RunCount} 次，失败 {result.FailureCount} 次");
    /// </code>
    /// </example>
    Task<ITaskHandle> ScheduleAsync(string id, TaskSchedule schedule, Func<CancellationToken, Task> work,
        CancellationToken cancellationToken = default);

    /// <summary>复用已有的 Quartz 作业。每次尝试在根容器创建独立作用域，退出时释放。作用域错误记录在 ScopeError，不触发中心的通信重试。</summary>
    /// <typeparam name="TJob">已在根容器按具体类型登记的 IJob，建议使用 Scoped 或 Transient。</typeparam>
    /// <param name="id">任务 ID，同时用作 Quartz JobKey 的名称。</param>
    /// <param name="schedule">支持 Cron 和 Interval。触发器及并发策略由中心管理。</param>
    /// <param name="cancellationToken">取消整条计划的令牌。</param>
    /// <returns>与委托任务相同的管理句柄。执行上下文的 JobDetail 指向中心的分发作业。</returns>
    /// <exception cref="ArgumentException">传入的计划不是 Cron 或 Interval，或 ID、规则参数无效。</exception>
    /// <exception cref="InvalidOperationException">根容器不能按具体类型解析作业、ID 已被占用或中心已停止。</exception>
    /// <exception cref="OperationCanceledException">登记开始前或登记过程中收到取消请求。</exception>
    Task<ITaskHandle> ScheduleAsync<TJob>(string id, TaskSchedule schedule, CancellationToken cancellationToken = default)
        where TJob : class, IJob;

    /// <summary>按 ID 查找活动任务。找不到或已经结束时返回 null。</summary>
    /// <param name="id">登记时使用的完整 ID，大小写必须一致。</param>
    /// <returns>当前占用此 ID 的句柄。计划结束后请使用之前保存的句柄查询结果。</returns>
    ITaskHandle? Find(string id);

    /// <summary>获取所有等待、运行或取消中的任务快照。已结束的任务从活动列表移除。</summary>
    /// <returns>每个活动计划一份快照。列表不会自动刷新，界面需要更新时可再次调用。</returns>
    IReadOnlyList<TaskSnapshot> GetActive();

    /// <summary>汇总当前仍占用 ID 的计划，供设备看板刷新。只读取内存快照，不访问 Quartz 或数据库。</summary>
    /// <param name="moduleName">只看指定模块时传入 ID 第一段，例如 Station01。传 null 汇总整个 Host。</param>
    /// <returns>同一次活动表查询的统计结果。已结束并移出活动表的任务请使用 GetHistory 查询。</returns>
    TaskOverview GetOverview(string? moduleName = null) => TaskOverview.Create(GetActive(), moduleName);

    /// <summary>异步订阅当前 Host 后续的登记、运行、排期、暂停、取消和结束快照。每位订阅者独立接收。</summary>
    /// <param name="cancellationToken">页面离开时取消，或退出 await foreach 释放订阅。</param>
    /// <returns>最多缓冲最近 128 条变化，慢订阅者可能丢失旧变化。首次显示和需要校准时请读取 GetActive。</returns>
    IAsyncEnumerable<TaskSnapshot> WatchAsync(CancellationToken cancellationToken = default);

    /// <summary>查询最近结束的计划，按结束顺序从新到旧排列。通过 TaskManagementOptions.HistoryCapacity 开启并限制数量。</summary>
    /// <returns>当前 Host 中已保留的最终快照。默认不开启历史，也不记录未成功登记的计划。</returns>
    IReadOnlyList<TaskSnapshot> GetHistory() => [];

    /// <summary>读取所有计划共用的有界逐轮历史，最近退出的轮次在前。默认关闭，不持有业务委托或异常对象。</summary>
    /// <returns>实际开始过的轮次。跳过、设备申请被拒绝等情况请查计划快照。</returns>
    IReadOnlyList<TaskRunRecord> GetRunHistory() => [];

    /// <summary>读取本中心持有、等待或正在记录通信故障的设备。只读取内存，不访问真实驱动。</summary>
    /// <returns>按互斥键排列的独立副本。设备空闲且没有故障记录时不再返回。</returns>
    IReadOnlyList<DeviceSnapshot> GetDevices() => [];

    /// <summary>按 ID 请求取消，不阻塞等待。任务不存在或已经在取消时返回 false。</summary>
    /// <param name="id">要停止的活动计划 ID。若 ID 可能被复用，优先调用原句柄的 <see cref="ITaskHandle.Cancel"/>。</param>
    /// <returns>本次成功发出取消请求时返回 true。要确认业务已退出，请等待对应句柄的 Completion。</returns>
    bool Cancel(string id);

    /// <summary>取消指定模块的当前批次并等待释放 ID，不等待业务通知。卸载模块前应使用 StopModuleAsync。</summary>
    /// <param name="moduleName">任务 ID 首个点号前的完整模块名，区分大小写。例如 Line01 匹配 Line01.Read，不匹配 Line010.Read。</param>
    /// <param name="cancellationToken">调用前已取消则不发出任何请求。发出请求后令牌仅中断等待，已经请求取消的计划仍会继续退出。</param>
    /// <returns>这批计划的最终快照，包含已在取消或清理中的计划。没有匹配项时返回空列表。业务故障通过各自的快照报告。</returns>
    /// <remarks>
    /// 模块应先停止提交新计划。调用只影响选中时的句柄，后续登记的任务即使复用了相同 ID 也不受影响。
    /// 等待被中断时业务可能仍在使用设备，不能据此判定设备已安全退出。
    /// </remarks>
    /// <exception cref="ArgumentException">模块名为空白或包含点号。</exception>
    /// <exception cref="InvalidOperationException">本次等待会形成循环或占用目标尚需的执行器。拒绝整批操作，不发出部分取消请求。</exception>
    /// <exception cref="OperationCanceledException">调用方取消了本次操作或等待。</exception>
    Task<IReadOnlyList<TaskSnapshot>> CancelModuleAsync(string moduleName, CancellationToken cancellationToken = default);

    /// <summary>关闭指定模块的任务登记入口，取消当前计划并等待收尾。模块重新启用时调用 <see cref="StartModule"/>。</summary>
    /// <param name="moduleName">任务 ID 首个点号前的完整模块名，区分大小写。即便暂无任务也会关闭入口。</param>
    /// <param name="cancellationToken">调用前取消不改变模块状态。中途取消只结束等待，入口仍关闭，可再次调用等待剩余任务。</param>
    /// <returns>已选中计划的最终结果。默认还会等待本模块内置定点执行器的失败和跳过通知退出，即使返回列表为空。</returns>
    /// <remarks>通过 DrainNotificationsOnModuleStop 选择是否等待通知。等待中断后仍须确认通知退出，方可释放设备资源。</remarks>
    /// <exception cref="ArgumentException">模块名为空白或包含点号。</exception>
    /// <exception cref="InvalidOperationException">等待会形成循环、占用目标所需的执行器，或在通知回调中等待通知排空。</exception>
    Task<IReadOnlyList<TaskSnapshot>> StopModuleAsync(string moduleName, CancellationToken cancellationToken = default);

    /// <summary>重新允许模块提交新计划。不会自动恢复以前的计划。</summary>
    /// <param name="moduleName">先前传给 StopModuleAsync 的模块名。</param>
    /// <returns>本次重新开放登记入口时为 true。模块本来就允许登记时返回 false。</returns>
    /// <exception cref="ArgumentException">模块名为空白或包含点号。</exception>
    /// <exception cref="InvalidOperationException">旧任务或需排空的通知尚未退出，或整个 Host 已开始停止。</exception>
    bool StartModule(string moduleName);
}

/// <summary>计划结束后仍可读取结果。句柄不需要 Dispose，任务中心负责清理调度资源。</summary>
public interface ITaskHandle {
    /// <summary>当前状态及执行统计。重复任务每轮结束后重新进入等待状态。</summary>
    TaskSnapshot Snapshot { get; }

    /// <summary>整个计划结束且中心释放 ID 后返回最终快照。通过 State 区分成功、失败、取消和跳过。</summary>
    /// <remarks>执行失败时从结果读取 LastError。定点任务的失败或跳过通知由独立队列分发，可能晚于此时完成。</remarks>
    /// <exception cref="InvalidOperationException">等待自身、同一后台队列未完成任务，或同一定点执行器、Quartz 池中等待或暂停的任务。</exception>
    Task<TaskSnapshot> Completion { get; }

    /// <summary>等待当前句柄结束。在任务回调内跨执行器等待时请使用该方法，以便检查等待链中的循环。</summary>
    /// <param name="cancellationToken">只控制本次等待，不取消目标任务。建议为跨任务等待设置期限。</param>
    /// <returns>与 Completion 相同的最终快照。</returns>
    /// <exception cref="InvalidOperationException">等待自身、直接或间接依赖同池排队任务，或与任务、模块通知排空形成循环依赖。</exception>
    Task<TaskSnapshot> WaitAsync(CancellationToken cancellationToken = default) => Completion.WaitAsync(cancellationToken);

    /// <summary>暂停尚未出队的后台或定点任务，或暂停 Quartz 后续触发。Quartz 正在等设备的轮次会撤销，已经进入业务的轮次继续执行。</summary>
    /// <param name="cancellationToken">控制本次调度器调用，不取消计划。</param>
    /// <returns>本次成功暂停为 true。重复操作、计划正收尾或执行器不支持时为 false。</returns>
    Task<bool> PauseAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);

    /// <summary>恢复已暂停的计划。暂停期间错过的时间按原迟到策略或 Quartz 的误触发策略处理。</summary>
    /// <param name="cancellationToken">控制本次调度器调用，不取消计划。</param>
    /// <returns>成功恢复时为 true，当前没有暂停或已结束时为 false。</returns>
    Task<bool> ResumeAsync(CancellationToken cancellationToken = default) => Task.FromResult(false);

    /// <summary>只取消这次登记，即使以后复用相同 ID 也不会取消新任务。不能在任务内部等待自身结束。</summary>
    /// <returns>首次发出请求返回 true。已经请求取消或开始收尾时返回 false。</returns>
    bool Cancel();
}

/// <summary>整条计划的状态。重复计划会在 Waiting 和 Running 之间多次切换。</summary>
public enum ScheduledTaskState {
    /// <summary>已占用 ID，正在登记、排队或等待下一次触发。上轮失败后允许继续时也会回到此状态。</summary>
    Waiting,
    /// <summary>已进入本轮业务代码，包含等待异步操作完成的时间。</summary>
    Running,
    /// <summary>已发出取消请求，业务退出或调度资源清理尚未完成。此时 ID 仍被占用。</summary>
    Cancelling,
    /// <summary>计划正常结束。允许失败后继续的计划仍可能有历史失败，请同时检查 FailureCount。</summary>
    Succeeded,
    /// <summary>执行或调度错误使整个计划结束。查看 LastError 获取原因。</summary>
    Failed,
    /// <summary>计划因取消请求结束，例如调用 Cancel、取消外部令牌或停止 Host。</summary>
    Cancelled,
    /// <summary>单次任务超过迟到容限，或 Quartz 末次触发被跳过、否决。重复计划可能已有执行记录。</summary>
    Skipped,
    /// <summary>暂停后续触发，仍占用任务 ID 和容量。可继续恢复或取消。</summary>
    Paused
}

/// <summary>一条尚未取得设备的申请。</summary>
/// <param name="Id">等待中的业务 ID。</param>
/// <param name="RegistrationId">本次登记标识，区分先后登记的同名任务。</param>
/// <param name="WaitDuration">从申请到查询时的实际等待时长。</param>
public sealed record DeviceWaiter(string Id, string RegistrationId, TimeSpan WaitDuration);

/// <summary>同一台设备在一次查询中的占用、排队和保护状态。</summary>
/// <param name="MutexKey">区分大小写的设备键。</param>
/// <param name="OwnerId">当前持有者的业务 ID，可能尚在等待执行位置。空闲时为 null。</param>
/// <param name="OwnerRegistrationId">当前持有者的登记标识。</param>
/// <param name="HeldDuration">从交接或首次取得设备开始的持有时长，空闲时为 null。</param>
/// <param name="Waiters">按实际申请顺序排列的等待者，不含持有者。</param>
/// <param name="ConsecutiveFailures">开启熔断时累计的连续通信故障轮次，不包含申请失败。</param>
/// <param name="BlockedUntil">冷却结束的 UTC 时间。null 表示当前允许申请。</param>
public sealed record DeviceSnapshot(string MutexKey, string? OwnerId, string? OwnerRegistrationId, TimeSpan? HeldDuration,
    IReadOnlyList<DeviceWaiter> Waiters, int ConsecutiveFailures, DateTimeOffset? BlockedUntil);

/// <summary>一轮已退出的业务记录，只保存数值和字符串，避免历史引用设备或异常对象。</summary>
/// <param name="Id">业务 ID。</param>
/// <param name="RegistrationId">登记标识，ID 复用后仍可区分。</param>
/// <param name="RunNumber">本次登记内从一开始的轮次。</param>
/// <param name="State">这一轮的结果，取成功、失败或取消。</param>
/// <param name="StartedAt">进入业务的 UTC 时刻。</param>
/// <param name="FinishedAt">本轮退出的 UTC 时刻。</param>
/// <param name="Duration">含通信重试和退避的业务耗时。</param>
/// <param name="MutexWait">取得设备前的等待时长，未设置设备键时为 null。</param>
/// <param name="StartDelay">实际开始相对计划时刻的延迟，无计划时刻时为 null。</param>
/// <param name="Retries">仅统计这一轮中心发起的额外尝试次数。</param>
/// <param name="ErrorType">失败时的异常类型名称。不会保存上轮的错误。</param>
public sealed record TaskRunRecord(string Id, string RegistrationId, long RunNumber, ScheduledTaskState State,
    DateTimeOffset StartedAt, DateTimeOffset FinishedAt, TimeSpan Duration, TimeSpan? MutexWait, TimeSpan? StartDelay,
    long Retries, string? ErrorType);

/// <summary>一次活动任务查询的汇总。等待设备和重试退避分别是 Waiting 和 Running 的子集，不重复计入 Active。</summary>
/// <param name="Active">仍占用 ID 的计划总数，包含登记和收尾中的计划。</param>
/// <param name="Waiting">等待执行的计划，包含未到触发时间、排队和等待设备的任务。</param>
/// <param name="Running">本轮已经开始的计划，包含重试期间的等待时间。</param>
/// <param name="Paused">暂停后续触发且当前没有执行业务的计划数。</param>
/// <param name="Cancelling">已经发出取消请求，尚未完全退出的计划数。</param>
/// <param name="WaitingForMutex">正在等其他计划释放同一设备的计划数。</param>
/// <param name="Retrying">正处于重试退避期的计划数，不包含已重新进入业务的尝试。</param>
/// <param name="WithFailures">存在未被后续成功清除的连续失败记录的计划数。</param>
public sealed record TaskOverview(int Active, int Waiting, int Running, int Paused, int Cancelling,
    int WaitingForMutex, int Retrying, int WithFailures) {
    /// <summary>已生成终态、正在从活动表移除的计划数。</summary>
    public int Finishing => Active - Waiting - Running - Paused - Cancelling;

    /// <summary>单次遍历快照，避免按状态分别查询而把同一任务算入多个状态。</summary>
    /// <param name="snapshots">仅遍历一次的活动快照序列，可由登记表直接提供。</param>
    /// <param name="moduleName">指定模块首段或 null，区分大小写。</param>
    /// <returns>没有匹配的计划时，各项都为零。</returns>
    internal static TaskOverview Create(IEnumerable<TaskSnapshot> snapshots, string? moduleName) {
        if (moduleName is not null) {
            ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);
            if (moduleName.Contains('.')) throw new ArgumentException("模块名不能包含点号。", nameof(moduleName));
        }
        int active = 0, waiting = 0, running = 0, paused = 0, cancelling = 0, blocked = 0, retrying = 0, failed = 0;
        foreach (var item in snapshots) {
            // 看板按模块频繁刷新时，直接匹配首段和分隔符，避免为每份快照截取新的模块名字符串。
            if (moduleName is not null && (item.Id.Length <= moduleName.Length || item.Id[moduleName.Length] != '.'
                || !item.Id.StartsWith(moduleName, StringComparison.Ordinal))) continue;
            active++;
            if (item.ConsecutiveFailures > 0) failed++;
            switch (item.State) {
                case ScheduledTaskState.Waiting:
                    waiting++;
                    if (item.IsWaitingForMutex) blocked++;
                    break;
                case ScheduledTaskState.Running:
                    running++;
                    if (item.NextRetryAt.HasValue) retrying++;
                    break;
                case ScheduledTaskState.Paused: paused++; break;
                case ScheduledTaskState.Cancelling: cancelling++; break;
            }
        }
        return new(active, waiting, running, paused, cancelling, blocked, retrying, failed);
    }
}

/// <summary>同一时刻的只读状态。时间为 UTC，RunCount 包含正在执行的一轮，LastError 保留最近一次失败原因。</summary>
/// <param name="Id">登记时的业务标识。同名计划再次登记时会从零开始统计。</param>
/// <param name="Schedule">登记时选择的时间规则和选项。最终快照清除定点通知委托，保留其余配置。</param>
/// <param name="State">读取快照时整条计划的状态。需要最终状态时请等待 <see cref="ITaskHandle.Completion"/>。</param>
/// <param name="RegisteredAt">中心为这次登记创建句柄的 UTC 时间，可能早于第一次执行很久。</param>
/// <param name="LastStartedAt">最近一轮实际开始的 UTC 时间。从未执行时为 null，跳过一轮不会更新。</param>
/// <param name="LastFinishedAt">最近一轮退出业务代码的 UTC 时间。第一轮结束前为 null，下一轮运行时仍保留上轮结束时间。</param>
/// <param name="RunCount">已经进入执行的轮数，包含运行中、失败和执行中被取消的轮次。未执行就跳过或取消的轮次不计入。</param>
/// <param name="FailureCount">累计失败次数。包含设备申请失败和导致计划结束的调度错误，后续执行成功不会清零。</param>
/// <param name="LastError">最近一次失败的异常。尚无失败时为 null。业务内部单独取消时，可从 InnerException 读取原始取消异常。</param>
public sealed record TaskSnapshot(string Id, TaskSchedule Schedule, ScheduledTaskState State,
    DateTimeOffset RegisteredAt, DateTimeOffset? LastStartedAt = null, DateTimeOffset? LastFinishedAt = null,
    long RunCount = 0, long FailureCount = 0, Exception? LastError = null) {
    /// <summary>调度器最近报告的下次计划时间，统一为 UTC。排队等待的后台任务、暂停、取消和终态均为空。</summary>
    public DateTimeOffset? NextRunTime { get; init; }

    /// <summary>已到执行时间，正等待同一互斥键的其他业务退出。此时不增加 RunCount，也不开始计算单轮超时。</summary>
    public bool IsWaitingForMutex { get; init; }

    /// <summary>本次登记累计实际开始的额外尝试次数。首次尝试和 Quartz 原生立即重试不计入。</summary>
    public long RetryCount { get; init; }

    /// <summary>本轮退避期结束的预计 UTC 时间。再次开始业务或取消时清空，与下一轮的 NextRunTime 相互独立。</summary>
    public DateTimeOffset? NextRetryAt { get; init; }

    /// <summary>区分相同业务 ID 的不同登记。异步刷新界面时可用它识别迟到的旧快照。</summary>
    public string? RegistrationId { get; init; }

    /// <summary>最近一轮业务实际耗时，使用单调时钟计算，排队时间不计入。第一轮结束前为空。</summary>
    public TimeSpan? LastDuration { get; init; }

    /// <summary>最近实际开始的一轮取得设备前等待了多久。未指定设备键或还没有执行过时为空。</summary>
    public TimeSpan? LastMutexWait { get; init; }

    /// <summary>最近一轮从计划触发时刻到实际开始的延迟，包括排队和等设备。后台任务没有计划时刻。</summary>
    public TimeSpan? LastStartDelay { get; init; }

    /// <summary>最近一次正常完成且未收到取消信号的业务轮次的 UTC 结束时间。失败、跳过和取消不会覆盖它。</summary>
    public DateTimeOffset? LastSucceededAt { get; init; }

    /// <summary>最近一次执行失败的 UTC 结束时间，包含单轮超时和类型化作业的作用域错误。设备申请失败和 Quartz 作业清理失败不会更新它。</summary>
    public DateTimeOffset? LastFailedAt { get; init; }

    /// <summary>已结束轮次的平均耗时，含失败和执行中取消，不计等待和跳过。首轮结束前为 null。</summary>
    public TimeSpan? AverageDuration { get; init; }

    /// <summary>本次登记中已结束轮次的最大业务耗时，未结束过任何一轮时为 null。</summary>
    public TimeSpan? MaxDuration { get; init; }

    /// <summary>中心确认的跳过次数，包括定点迟到、暂停撤销的 Quartz 设备等待和末轮跳过。未收到回调的 Quartz 中间漏触发无法逐次计数。</summary>
    public long SkippedCount { get; init; }

    /// <summary>连续失败的轮数，包含设备等待和分发失败。成功后清零，正常响应取消不增加次数。</summary>
    public long ConsecutiveFailures { get; init; }

    /// <summary>进入业务前因循环等待、Quartz 设备等待名额已满或申请超时而失败的次数。计入 FailureCount，不增加 RunCount。</summary>
    public long DispatchFailureCount { get; init; }

    /// <summary>最近一次类型化作业创建作用域、解析实例或释放作用域时的错误。业务同时失败时，LastError 仍保留业务异常。</summary>
    public Exception? ScopeError { get; init; }

    /// <summary>Quartz 作业清理重试仍失败时的异常。业务异常保留在 LastError，清理失败不重复计作业务失败。</summary>
    public Exception? CleanupError { get; init; }

    /// <summary>按 ID 首个点号前的部分识别模块，例如 Station01.Read 归入 Station01。未提供模块前缀时为 null。</summary>
    public string? ModuleName => ModuleOf(Id);

    /// <summary>容量统计和快照显示共用的模块名解析方法，大小写与任务 ID 一样按原值保留。</summary>
    /// <param name="id">已登记或即将登记的任务 ID。</param>
    /// <returns>模块前缀，或表示未分组的 null。</returns>
    internal static string? ModuleOf(string id) {
        var dot = id.IndexOf('.');
        return dot > 0 ? id[..dot] : null;
    }
}

/// <summary>单轮内的通信异常重试。仅用于允许重复执行的操作，避免重复下发设备指令。</summary>
/// <param name="MaxRetries">首次调用之外最多再尝试几次，必须为正数。例如 2 表示本轮最多调用三次。</param>
/// <param name="Delay">首次重试前的等待时间，至少一毫秒。未设 MaxDelay 时每次等待相同时间。</param>
/// <param name="MaxDelay">可选的指数退避上限。指定时每次间隔翻倍直至达到上限，不能小于 Delay。</param>
public sealed record TaskRetryPolicy(int MaxRetries, TimeSpan Delay, TimeSpan? MaxDelay = null);

/// <summary>只选择调度规则，业务委托始终使用相同签名。每个重复计划内的工作不会并发执行。</summary>
public abstract record TaskSchedule {
    /// <summary>由下方具体规则调用。登记时直接创建 Background、Once、Daily、Cron 或 Interval。</summary>
    private TaskSchedule() { }

    /// <summary>
    /// 同一个 Host 内的设备互斥键，按大小写精确匹配，例如 PLC.Line01。默认 null 不参与互斥。
    /// 相同键的计划跨模块、跨执行器按实际申请顺序串行运行，直到本轮业务及其重试真正结束。通知回调不持有设备。
    /// 内置后台和定点队列等待设备时让出执行名额。Quartz 在等待期间保留本次分发的执行位置。
    /// </summary>
    public string? MutexKey { get; init; }

    /// <summary>
    /// 设备申请的等待上限。默认 null 表示不限时，设置时须指定 MutexKey，范围为 1 至 4294967294 毫秒。
    /// 仅从申请设备计时到取得设备为止。超时记一次分发失败，不进入业务或通信重试。业务期限另由 RunTimeout 控制。
    /// </summary>
    public TimeSpan? MutexTimeout { get; init; }

    /// <summary>
    /// 可选的单轮重试策略，默认关闭。仅处理 IOException、SocketException 和业务抛出的 TimeoutException。
    /// 退避和所有尝试共享 RunTimeout；整条计划取消、单轮期限耗尽和 Quartz 原生指令不会触发此策略。
    /// </summary>
    public TaskRetryPolicy? Retry { get; init; }

    /// <summary>
    /// 每次实际执行业务的协作超时，至少一毫秒，默认 null。等待触发和排队时间不计入。
    /// 到期会取消传给业务的令牌，业务以取消异常退出时计一次超时失败。忽略取消的业务仍占用执行位置。
    /// 仅单轮到期且业务自行处理后正常返回时，按成功记录。整条计划取消时不会更新成功时间。
    /// Once 和 Daily 未在此指定时沿用各自 Options.RunTimeout，同时设置时以这里为准。
    /// </summary>
    public TimeSpan? RunTimeout { get; init; }

    /// <summary>校验和执行共用的实际超时。优先采用计划级设置，兼容调用方原有的定点选项。</summary>
    internal TimeSpan? EffectiveRunTimeout => RunTimeout ?? (this switch {
        Once once => once.Options?.RunTimeout,
        Daily daily => daily.Options?.RunTimeout,
        _ => null
    });

    /// <summary>
    /// Daily、Cron 和 Interval 连续失败达到此次数后停止，设为正整数，默认 null 不限次数。
    /// 成功一轮即清零，跳过不计数。StopOnFailure 为 true 时首次失败就停止。
    /// Quartz 原生立即重试仍属于当前触发，达到此阈值时中心停止后续业务执行。
    /// </summary>
    public int? MaxConsecutiveFailures { get; init; }

    /// <summary>加入后台队列，轮到时执行一次。</summary>
    /// <param name="Priority">
    /// 排队优先级，默认为 <c>Normal</c>。队列按 <c>High</c>、<c>Normal</c>、<c>Low</c> 的顺序取任务。
    /// 同一优先级先到先执行，高优先级任务也要等正在执行的任务结束。
    /// </param>
    public sealed record Background(WorkPriority Priority = WorkPriority.Normal) : TaskSchedule;

    /// <summary>在指定日期和时间执行一次。</summary>
    /// <param name="At">包含日期、时间和 UTC 偏移量的执行时刻。例如 <c>DateTimeOffset.Now.AddMinutes(10)</c> 表示十分钟后。</param>
    /// <param name="Options">
    /// 单次执行选项。默认过期仍执行，不限制运行时长。可用 <see cref="OnceWorkOptions.MaxLateness"/> 设置允许迟到的时长，
    /// 超过后跳过本次执行。还可设置运行超时以及失败、跳过时的通知。
    /// </param>
    public sealed record Once(DateTimeOffset At, OnceWorkOptions? Options = null) : TaskSchedule;

    /// <summary>按指定时区的钟点每天执行一次。</summary>
    /// <param name="At">每天的执行时间。例如 <c>new TimeOnly(8, 30)</c> 表示每天早上 8 点半。登记时若今天的时间已过，则从下一个有效日期开始。</param>
    /// <param name="Options">
    /// 每日执行选项。默认使用本地时区，迟到超过 5 分钟跳过当天，单次失败后次日继续。
    /// 可设置时区、夏令时跳时和回拨的处理策略、迟到容限、运行超时、失败是否停止以及通知回调。
    /// </param>
    public sealed record Daily(TimeOnly At, DailyWorkOptions? Options = null) : TaskSchedule;

    /// <summary>按 Quartz Cron 表达式执行。Quartz 判定错过触发时，跳过该次，等待下一个匹配时刻。</summary>
    /// <param name="Expression">
    /// 依次填写秒、分、时、日、月、星期，还可在末尾指定年份。例如 <c>0 0 8 ? * MON-FRI</c> 表示每周一至周五早上 8 点。
    /// </param>
    /// <param name="TimeZone">解释表达式中日期和时间的时区。默认使用本地时区，传入 <see cref="TimeZoneInfo.Utc"/> 则按 UTC 执行。</param>
    /// <param name="StopOnFailure">某次执行失败后是否结束整个计划。默认 <c>false</c>，记录失败并保留后续触发。设为 <c>true</c> 时首次失败就停止。</param>
    public sealed record Cron(string Expression, TimeZoneInfo? TimeZone = null, bool StopOnFailure = false) : TaskSchedule;

    /// <summary>从首次触发时刻起，按固定间隔重复执行。同一计划的各轮不会并发执行。</summary>
    /// <param name="Every">相邻计划触发时刻的间隔，至少 1 毫秒。有限计划的末次时间必须可表示，不限次数时至少要能安排第二次触发。</param>
    /// <param name="Count">计划触发总次数，包含首次。指定时必须大于 0，传 <c>1</c> 只触发一次，默认 <c>null</c> 表示不限次数。Quartz 立即重试会额外增加 RunCount。</param>
    /// <param name="StartAt">首次触发的日期和时间。默认 <c>null</c> 表示尽快开始，传入 <c>DateTimeOffset.Now.AddSeconds(10)</c> 表示十秒后开始。</param>
    /// <param name="StopOnFailure">默认 <c>false</c>，单次失败后继续执行剩余轮次。设为 <c>true</c> 时首次失败就停止，即使还没达到 <c>Count</c>。</param>
    /// <example><c>new TaskSchedule.Interval(TimeSpan.FromSeconds(5), Count: 3)</c> 会尽快执行第一次，计划在第 5 秒和第 10 秒再各执行一次。</example>
    public sealed record Interval(TimeSpan Every, int? Count = null, DateTimeOffset? StartAt = null,
        bool StopOnFailure = false) : TaskSchedule;
}
