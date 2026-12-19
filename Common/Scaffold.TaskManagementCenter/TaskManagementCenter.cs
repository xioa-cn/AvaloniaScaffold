using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Quartz;
using Scaffold.DependencyInjection.Background;

namespace Scaffold.TaskManagementCenter;

/// <summary>每个 Host 维护一份活动任务表。仅管理通过本中心登记的任务，不接管其他模块直接创建的 Quartz 作业。</summary>
/// <param name="background">串行消费的后台优先级队列，处理尽快执行一次的 Background 计划。</param>
/// <param name="scheduled">定点执行器，负责 Once 和 Daily 的到期检查、运行期限、通知和每日重排。</param>
/// <param name="factory">获取 Host 共享的 Quartz 调度器，供 Cron 和 Interval 登记及删除作业。</param>
/// <param name="clock">提供快照的 UTC 时间，以及 Cron 未指定时区时使用的本地时区。</param>
/// <param name="logger">任务中心的分类日志。由 Host 提供，或由注册时传入的日志工厂创建，供所有句柄共用。</param>
/// <param name="scopes">根容器的作用域工厂。每次类型化作业执行时，都创建并异步释放独立作用域。</param>
/// <param name="registrations">检查根容器是否登记了指定作业类型，避免等到首次触发时才发现缺少注册。</param>
/// <param name="monitor">Host 共享的巡检服务，检查失去触发来源的 Cron 和 Interval 计划。</param>
/// <param name="options">可选的全局及模块容量、告警阈值和最近历史保留条数。</param>
/// <remarks>
/// 从 ScheduleAsync 开始阅读。两个重载先把业务转换成统一委托，再由 RegisterAsync 占用 ID、选择执行器。
/// 执行器每轮调用 ManagedTask，ObserveAsync 只等待整条计划结束。Host 停机时也通过同一份活动表取消任务。
/// </remarks>
internal sealed class TaskManagementCenter(IBackgroundWorkQueue background, IScheduledTimeWork scheduled,
    ISchedulerFactory factory, TimeProvider clock, ILogger<TaskManagementCenter> logger,
    IServiceScopeFactory scopes, IServiceProviderIsService registrations, TaskMonitorService monitor,
    IOptions<TaskManagementOptions> options)
    : ITaskManagementCenter, IHostedService {
    /// <summary>本 Host 唯一的登记表，统一处理容量、模块生命周期、历史和状态订阅。</summary>
    private readonly TaskRegistry _registry = new(options.Value, clock, logger, background);

    /// <summary>提交尽快执行一次的后台计划。</summary>
    private readonly BackgroundTaskExecutor _background = new(background);

    /// <summary>提交单次和每日计划，共用 Host 的定点队列。</summary>
    private readonly ScheduledTaskExecutor _scheduled = new(scheduled);

    /// <summary>封装 Quartz 资源生命周期，每个中心使用独立的作业归属标识。</summary>
    private readonly QuartzTaskExecutor _quartz = new(factory, clock, monitor, logger);

    /// <inheritdoc/>
    public ITaskHandle? Find(string id) => _registry.Find(id);

    /// <inheritdoc/>
    public IReadOnlyList<TaskSnapshot> GetActive() => _registry.GetActive();

    /// <inheritdoc/>
    public TaskOverview GetOverview(string? moduleName = null) => _registry.GetOverview(moduleName);

    /// <inheritdoc/>
    public IAsyncEnumerable<TaskSnapshot> WatchAsync(CancellationToken cancellationToken = default) =>
        _registry.WatchAsync(cancellationToken);

    /// <inheritdoc/>
    public IReadOnlyList<TaskSnapshot> GetHistory() => _registry.GetHistory();

    /// <inheritdoc/>
    public IReadOnlyList<TaskRunRecord> GetRunHistory() => _registry.GetRunHistory();

    /// <inheritdoc/>
    public IReadOnlyList<DeviceSnapshot> GetDevices() => _registry.GetDevices();

    /// <inheritdoc/>
    public bool Cancel(string id) => _registry.Find(id)?.Cancel() ?? false;

    /// <inheritdoc/>
    public Task<IReadOnlyList<TaskSnapshot>> CancelModuleAsync(string moduleName,
        CancellationToken cancellationToken = default) =>
        _registry.CancelModuleAsync(moduleName, closeRegistration: false, cancellationToken);

    /// <inheritdoc/>
    public Task<IReadOnlyList<TaskSnapshot>> StopModuleAsync(string moduleName,
        CancellationToken cancellationToken = default) =>
        _registry.CancelModuleAsync(moduleName, closeRegistration: true, cancellationToken);

    /// <inheritdoc/>
    public bool StartModule(string moduleName) => _registry.StartModule(moduleName);

    /// <summary>登记普通异步委托。所有时间规则都使用相同的业务签名，委托无需了解 Quartz。</summary>
    /// <param name="id">本次计划的唯一标识。旧句柄的 Completion 完成后可复用。</param>
    /// <param name="schedule">决定何时触发、执行几次以及出错后是否继续的规则。</param>
    /// <param name="work">每次触发要执行的工作，接收本轮令牌，返回覆盖本轮全部操作的 Task。</param>
    /// <param name="cancellationToken">控制整条计划的外部令牌，登记完成后取消仍然有效。</param>
    /// <returns>登记成功时返回句柄。执行结果从句柄的 Completion 获取。</returns>
    public Task<ITaskHandle> ScheduleAsync(string id, TaskSchedule schedule, Func<CancellationToken, Task> work,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(work);
        return RegisterAsync(id, schedule, (_, token) => work(token), cancellationToken);
    }

    /// <summary>将已注册的 Quartz 作业适配成统一委托。每轮执行时再解析作业，避免在等待期间占用作用域资源。</summary>
    /// <typeparam name="TJob">根容器按具体类型登记的作业，例如通过 AddScoped 登记的报表作业。</typeparam>
    /// <param name="id">活动任务的业务 ID，同时作为 Quartz 作业名称。</param>
    /// <param name="schedule">仅支持能提供 IJobExecutionContext 的 Cron 和 Interval。</param>
    /// <param name="cancellationToken">整条计划的取消令牌。作业的 Execute 接收与本轮 Quartz 令牌合并后的令牌。</param>
    /// <returns>包含每轮执行统计和整条计划最终结果的句柄。</returns>
    public Task<ITaskHandle> ScheduleAsync<TJob>(string id, TaskSchedule schedule, CancellationToken cancellationToken = default)
        where TJob : class, IJob {
        if (schedule is not (TaskSchedule.Cron or TaskSchedule.Interval))
            throw new ArgumentException("IJob 需要 Quartz 的 Cron 或 Interval 计划。", nameof(schedule));
        if (!registrations.IsService(typeof(TJob)))
            throw new InvalidOperationException($"请在根容器中注册作业 {typeof(TJob).Name}。");

        return RegisterAsync(id, schedule, ExecuteJobAsync<TJob>, cancellationToken);
    }

    /// <summary>区分容器和业务错误，避免释放作用域抛出的通信异常触发业务重试。</summary>
    /// <param name="error">创建、解析或释放作用域时的异常。</param>
    /// <param name="business">释放失败前已发生的业务异常，保留其堆栈和 Quartz 原生指令。</param>
    internal sealed class ScopeFailure(Exception error, Exception? business = null)
        : Exception("类型化作业的作用域操作失败。", error) {
        /// <summary>已执行的业务发生的异常，尚未执行或已正常返回时为空。</summary>
        internal Exception? Business { get; } = business;
    }

    /// <summary>每次尝试都创建独立作用域。只有 Execute 抛出且作用域正常释放的异常才能进入通信重试。</summary>
    /// <typeparam name="TJob">根容器中登记的 Quartz 作业类型。</typeparam>
    /// <param name="context">当前 Quartz 触发的上下文。</param>
    /// <param name="token">本轮共享的业务期限和取消令牌。</param>
    private async Task ExecuteJobAsync<TJob>(IJobExecutionContext? context, CancellationToken token) where TJob : class, IJob {
        AsyncServiceScope scope;
        try { scope = scopes.CreateAsyncScope(); }
        catch (Exception error) { throw new ScopeFailure(error); }
        Exception? failure = null;
        try {
            TJob job;
            try { job = scope.ServiceProvider.GetRequiredService<TJob>(); }
            catch (Exception error) { throw new ScopeFailure(error); }
            await job.Execute(context!, token).ConfigureAwait(false);
        } catch (Exception error) {
            failure = error;
            throw;
        } finally {
            try { await scope.DisposeAsync().ConfigureAwait(false); }
            catch (Exception error) {
                if (failure is ScopeFailure previous)
                    throw new ScopeFailure(new AggregateException(previous.InnerException!, error));
                throw new ScopeFailure(error, failure);
            }
        }
    }

    /// <summary>两个公开入口共用的登记流程。先占用 ID，再交给执行器，登记失败会回滚占位并向调用方抛出异常。</summary>
    /// <param name="id">非空白业务 ID。在同一把锁内检查重复并添加到活动表。</param>
    /// <param name="schedule">具体时间规则，用于选择后台队列、定点执行器或 Quartz。</param>
    /// <param name="work">统一后的工作委托。第一个参数为可空的 Quartz 上下文，第二个参数为本轮执行令牌。</param>
    /// <param name="cancellationToken">外部生命周期令牌。已取消时直接退出，登记后由句柄持续监听。</param>
    /// <returns>已交给执行器的句柄。立即执行的任务可能在调用方拿到句柄之前就已经完成。</returns>
    private async Task<ITaskHandle> RegisterAsync(string id, TaskSchedule schedule,
        Func<IJobExecutionContext?, CancellationToken, Task> work, CancellationToken cancellationToken) {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(schedule);
        cancellationToken.ThrowIfCancellationRequested();
        WorkTimeout.Validate(schedule.EffectiveRunTimeout);
        if (schedule.MutexKey is not null) ArgumentException.ThrowIfNullOrWhiteSpace(schedule.MutexKey, nameof(schedule.MutexKey));
        if (schedule.MutexTimeout.HasValue && schedule.MutexKey is null)
            throw new ArgumentException("设置设备等待超时必须同时指定 MutexKey。", nameof(schedule.MutexTimeout));
        if (!WorkTimeout.IsValid(schedule.MutexTimeout))
            throw new ArgumentOutOfRangeException(nameof(schedule.MutexTimeout), "设备等待超时必须在 1 至 4294967294 毫秒之间。");
        if (schedule.Retry is { } retry) {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(retry.MaxRetries, nameof(retry.MaxRetries));
            if (!WorkTimeout.IsValid(retry.Delay))
                throw new ArgumentOutOfRangeException(nameof(retry.Delay), "重试间隔必须在 1 至 4294967294 毫秒之间。");
            if (!WorkTimeout.IsValid(retry.MaxDelay) || retry.MaxDelay < retry.Delay)
                throw new ArgumentOutOfRangeException(nameof(retry.MaxDelay), "退避上限必须是有效的定时器间隔且不小于首次间隔。");
        }
        if (schedule.MaxConsecutiveFailures is <= 0)
            throw new ArgumentOutOfRangeException(nameof(schedule.MaxConsecutiveFailures), "连续失败停止次数必须为正数。");
        if (schedule.MaxConsecutiveFailures.HasValue && schedule is TaskSchedule.Background or TaskSchedule.Once)
            throw new ArgumentException("只有重复计划可以设置连续失败停止次数。", nameof(schedule));

        schedule = ScheduledTaskExecutor.Normalize(schedule);
        var (entry, notifications) = _registry.Reserve(id, schedule, work, cancellationToken);
        // 执行器拒绝时同样归还占位，但不把登记失败的请求写入完成历史。
        var accepted = false;
        void Remove() => _registry.Release(entry, notifications, accepted);

        try {
            // 后台和定点队列同步完成登记，返回的 Task 表示计划结束。不能在这里 await 每日计划。
            Task lifetime = schedule switch {
                TaskSchedule.Background rule => _background.Register(entry, rule),
                TaskSchedule.Once or TaskSchedule.Daily => _scheduled.Register(entry, schedule, notifications),
                TaskSchedule.Cron or TaskSchedule.Interval => await _quartz.RegisterAsync(entry).ConfigureAwait(false),
                _ => throw new ArgumentOutOfRangeException(nameof(schedule))
            };
            accepted = true;
            // 不输出委托和完整选项，防止日志携带业务参数。即时任务可能在登记返回前已执行。
            TaskLog.Registered(logger, id, schedule);
            // 由观察任务负责等待并发布最终结果，登记方法立即返回。这样每日计划不会阻塞模块初始化。
            _ = ObserveAsync(entry, lifetime, Remove);
            return entry;
        } catch (Exception error) {
            // 队列已满、Cron 无效或 Quartz 拒绝登记时回滚占位，调用方可以修正后用原 ID 重试。
            await entry.FinishAsync(error is OperationCanceledException ? ScheduledTaskState.Cancelled : ScheduledTaskState.Failed,
                error is OperationCanceledException ? null : error, Remove).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>等待执行器报告整条计划结束，将不同执行器的返回值、取消和异常转换为统一的最终状态。</summary>
    /// <param name="entry">当前这次登记的句柄，保存各轮统计并负责发布最终结果。</param>
    /// <param name="lifetime">
    /// 执行器返回的计划完成任务。Once 可以报告迟到跳过，Quartz 返回明确的终态，
    /// 后台队列和每日执行器通过 Task 的正常完成、取消或异常报告结果。
    /// </param>
    /// <param name="remove">从中心活动表删除本次登记的回调，交给句柄在收尾时调用。</param>
    /// <returns>计划已结束且句柄已完成收尾。外部调用方应等待句柄的 Completion。</returns>
    private static async Task ObserveAsync(ManagedTask entry, Task lifetime, Action remove) {
        var state = ScheduledTaskState.Succeeded;
        Exception? failure = null;
        try {
            if (lifetime is Task<ScheduledTaskState> quartz) {
                state = await quartz.ConfigureAwait(false);
            } else {
                await lifetime.ConfigureAwait(false);
                if (lifetime is Task<OnceWorkResult> once && await once.ConfigureAwait(false) == OnceWorkResult.SkippedLate)
                    state = ScheduledTaskState.Skipped;
            }
        } catch (OperationCanceledException) when (lifetime.IsCanceled || entry.Token.IsCancellationRequested) {
            state = ScheduledTaskState.Cancelled;
        } catch (Exception error) {
            state = ScheduledTaskState.Failed;
            failure = error;
        }
        await entry.FinishAsync(state, failure, remove).ConfigureAwait(false);
    }

    /// <summary>把 Quartz 的执行请求匹配到原始登记，防止迟到的旧请求影响同名新计划。</summary>
    /// <param name="key">作业键。组名限定中心的管理范围，名称用于查找业务 ID。</param>
    /// <param name="trigger">触发器键。名称必须与当前句柄的 RegistrationId 一致。</param>
    /// <returns>两组标识都匹配时返回原句柄，否则忽略该回调并返回 null。</returns>
    private ManagedTask? FindRegistration(JobKey key, TriggerKey trigger) =>
        key.Group == QuartzTaskExecutor.QuartzGroup && trigger.Group == QuartzTaskExecutor.QuartzGroup
            && _registry.Find(key.Name) is { } entry
            && entry.RegistrationId == trigger.Name ? entry : null;

    /// <summary>所有中心计划共用的 Quartz 分发作业。Quartz 只保存标识，真正的业务委托保存在进程内的句柄中。</summary>
    /// <param name="center">根容器中的任务中心单例，用于查找本次登记。</param>
    /// <remarks>禁止并发执行的范围是同一个 JobKey。不同业务 ID 的计划仍可并行执行。</remarks>
    [DisallowConcurrentExecution]
    internal sealed class DispatchJob(TaskManagementCenter center) : IJob {
        /// <summary>每次触发时重新核对作业和触发器标识，匹配后才进入本轮业务。</summary>
        /// <param name="context">Quartz 提供的作业键、触发器键、下次触发时间等本轮信息。</param>
        /// <param name="cancellationToken">Quartz 发给本轮执行的中断信号，由句柄与计划令牌合并。</param>
        /// <returns>本轮业务结束时完成。若原计划已移除或 ID 已复用，则直接忽略旧触发。</returns>
        public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) {
            var entry = center.FindRegistration(context.JobDetail.Key, context.Trigger.Key);
            return entry?.RunQuartzAsync(context, cancellationToken) ?? ValueTask.CompletedTask;
        }
    }

    /// <summary>Host 启动回调。三个执行器各自启动，中心自身无需再创建消费线程。</summary>
    /// <param name="cancellationToken">Host 启动期限令牌。中心没有需要等待的启动工作。</param>
    /// <returns>已完成的启动任务。</returns>
    Task IHostedService.StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>停止接收新计划，向所有活动计划发出取消请求，再统一等待它们退出。</summary>
    /// <param name="cancellationToken">Host 的停机等待期限。到期后中止等待，已经发出的业务取消请求仍然有效。</param>
    /// <returns>所有活动句柄完成收尾后返回。</returns>
    /// <exception cref="OperationCanceledException">等待业务退出时 Host 的停机期限已到。</exception>
    Task IHostedService.StopAsync(CancellationToken cancellationToken) => _registry.StopAsync(cancellationToken);
}
