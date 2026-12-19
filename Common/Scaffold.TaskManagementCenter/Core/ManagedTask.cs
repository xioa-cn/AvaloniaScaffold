using Microsoft.Extensions.Logging;
using Quartz;
using Scaffold.DependencyInjection.Background;

namespace Scaffold.TaskManagementCenter;

/// <summary>一次登记对应一个句柄。委托只保留到计划结束，旧句柄不会引用后来登记的同名任务。</summary>
/// <remarks>
/// 一次登记可以运行多轮。每轮由 ExecuteRoundAsync 更新业务统计，整个计划只由 FinishAsync 收尾一次。
/// Quartz 额外需要一个内部信号，先通知中心删除作业，再让调用方从 Completion 取得结果并复用 ID。
/// </remarks>
internal sealed partial class ManagedTask : ITaskHandle {
    /// <summary>当前异步调用链正在执行的计划。跨 await 保留，用于识别等待自身或同一串行队列的操作。</summary>
    private static readonly AsyncLocal<ExecutionScope?> CurrentExecution = new();

    /// <summary>标识一轮实际执行。即使同名计划重新登记，也只比较句柄实例。</summary>
    /// <param name="entry">当前正在调用业务委托的句柄。</param>
    private sealed class ExecutionScope(ManagedTask entry) : IDisposable {
        /// <summary>退出时置空，让已捕获执行上下文的子操作停止拦截，也避免它们长期持有旧句柄。</summary>
        internal volatile ManagedTask? Entry = entry;

        /// <summary>进入当前异步执行链之前的标记，离开时恢复。</summary>
        private readonly ExecutionScope? _previous = CurrentExecution.Value;

        /// <summary>将本轮标记写入异步上下文。</summary>
        internal ExecutionScope Enter() {
            CurrentExecution.Value = this;
            return this;
        }

        /// <summary>本轮退出后，子操作可以正常等待计划结束。</summary>
        public void Dispose() {
            if (Entry is { } current) current._waits?.Exit(current);
            Entry = null;
            CurrentExecution.Value = _previous;
        }
    }

    /// <summary>仅后台计划保存队列身份。计划结束后释放，旧句柄不会一直引用队列。</summary>
    private IBackgroundWorkQueue? _background;

    /// <summary>保护本次登记的状态、计数和取消流程。锁内只更新状态，执行用户委托和等待异步操作都在锁外进行。</summary>
    private readonly Lock _gate = new();

    /// <summary>记录登记时间和每轮起止时间的时钟，统一读取 UTC。</summary>
    private readonly TimeProvider _clock;

    /// <summary>由中心传入的共享日志器，所有执行器都用这个分类记录业务失败和计划结果。句柄不负责释放日志工厂。</summary>
    private readonly ILogger _logger;

    /// <summary>请求取消后等待整条计划退出的告警期限。未开启时不创建等待任务。</summary>
    private readonly TimeSpan? _cancellationWarningAfter;

    /// <summary>中心为整条计划创建的取消源。句柄取消、外部令牌取消和 Host 停止都通过它通知执行器。</summary>
    private readonly CancellationTokenSource _stop = new();

    /// <summary>把调用方令牌的取消转发给本句柄。收尾时解除注册，避免长寿命令牌一直引用已结束的计划。</summary>
    private readonly CancellationTokenRegistration _external;

    /// <summary>交给调用方的最终结果。移出活动表后才设置，异步唤醒等待者，避免在收尾线程上直接运行调用方代码。</summary>
    private readonly TaskCompletionSource<TaskSnapshot> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>供中心等待 Quartz 停止触发的内部信号。此时可能还要删除作业，外部应继续等待 Completion。</summary>
    private readonly TaskCompletionSource<ScheduledTaskState> _quartzDone = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>仅 Quartz 需要。立即触发可能早于 ScheduleJob 返回，等中心确认登记成功后才允许进入业务。</summary>
    private readonly TaskCompletionSource<bool>? _quartzAccepted;

    /// <summary>每轮调用的业务委托。第一个参数只在 Quartz 执行时有值，第二个参数控制本轮。收尾时清空以释放委托捕获的对象。</summary>
    private Func<IJobExecutionContext?, CancellationToken, Task>? _work;

    /// <summary>最近一次状态和统计。每次通过 with 创建新记录，已交给界面的旧快照保持不变。</summary>
    private TaskSnapshot _snapshot;

    /// <summary>仅本次登记使用的耗时累计器，同一 ID 重新登记时从零开始。</summary>
    private readonly TaskMetrics _metrics = new();

    /// <summary>中心共用的逐轮历史，句柄结束时解除引用，避免旧句柄保留其他任务的历史。</summary>
    private TaskHistory? _history;

    /// <summary>这次取得设备所用时长。只在真正进入业务时才写入快照，跳过或拒绝不改写上轮指标。</summary>
    private TimeSpan? _mutexWait;

    /// <summary>无需获取句柄锁即可在设备等待图中读取的固定业务标识。</summary>
    internal string Id { get; }

    /// <summary>首次调用 CancelAsync 后返回的任务。非空表示已经请求取消，收尾时要等已注册的取消回调执行完毕。</summary>
    private Task? _cancellation;

    /// <summary>已进入本轮业务，或 Quartz 正保留分发上下文等待设备。取消时必须等本轮退出后再通知 Quartz 清理。</summary>
    private bool _running;

    /// <summary>是否已进入整条计划的收尾阶段。此后拒绝新一轮执行和新的取消请求，避免改写即将发布的结果。</summary>
    private bool _ending;

    /// <summary>为一次登记创建独立的句柄、取消源和统计记录，初始状态为等待执行。</summary>
    /// <param name="id">任务中心已检查过的业务 ID，在活动表中唯一。</param>
    /// <param name="schedule">本次登记采用的时间规则，用于读取超时和失败处理策略。</param>
    /// <param name="work">统一后的业务入口。普通委托忽略 Quartz 上下文，类型化作业通过上下文读取本轮触发信息。</param>
    /// <param name="clock">由 Host 提供的时钟，便于所有计划使用同一时间来源。</param>
    /// <param name="lifetime">调用方给整条计划的令牌。默认令牌不会主动取消，句柄仍可随时发出取消请求。</param>
    /// <param name="logger">中心使用的日志器，按任务 ID 和执行轮数区分记录。</param>
    /// <param name="background">当前 Host 的串行队列，用于识别同队列等待。</param>
    /// <param name="cancellationWarningAfter">从第一次请求取消到发出未退出警告的时间，null 关闭。</param>
    /// <param name="changes">当前中心的有界快照订阅。</param>
    /// <param name="waits">当前中心的跨任务等待关系。</param>
    /// <param name="history">按中心配置限量保存实际业务轮次的记录器。</param>
    internal ManagedTask(string id, TaskSchedule schedule, Func<IJobExecutionContext?, CancellationToken, Task> work,
        TimeProvider clock, CancellationToken lifetime, ILogger logger, IBackgroundWorkQueue background,
        TimeSpan? cancellationWarningAfter, TaskChanges changes, TaskWaitGraph waits, TaskHistory history) {
        Id = id;
        _history = history;
        _changes = changes;
        _waits = waits;
        _cancellationWarningAfter = cancellationWarningAfter;
        MutexKey = schedule.MutexKey;
        ExecutorPool = schedule switch {
            TaskSchedule.Background => TaskWaitGraph.Pool.Background,
            TaskSchedule.Once or TaskSchedule.Daily => TaskWaitGraph.Pool.Scheduled,
            _ => TaskWaitGraph.Pool.Quartz
        };
        _background = schedule is TaskSchedule.Background ? background : null;
        if (schedule is TaskSchedule.Cron or TaskSchedule.Interval)
            _quartzAccepted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _clock = clock;
        _logger = logger;
        Token = _stop.Token;
        _work = work;
        // 登记时只填 RegisteredAt。等真正进入和退出业务代码后，才分别写入 LastStartedAt 和 LastFinishedAt。
        _next = (schedule as TaskSchedule.Once)?.At.ToUniversalTime();
        _snapshot = new(id, schedule, ScheduledTaskState.Waiting, RegisteredAt: clock.GetUtcNow()) {
            NextRunTime = _next, RegistrationId = RegistrationId
        };
        _external = lifetime.UnsafeRegister(static state => ((ManagedTask)state!).Cancel(), this);
    }

    /// <summary>读取当前快照。一次读取可同时得到相互对应的状态、时间和次数。</summary>
    public TaskSnapshot Snapshot { get { lock (_gate) return _snapshot; } }

    /// <summary>所有调用方共享的完成任务。重复计划执行完其中一轮时不会完成。</summary>
    public Task<TaskSnapshot> Completion {
        get {
            // Task 在返回后无法区分 await 和普通读取，必须在交出未完成的任务前拦截。
            if (CurrentExecution.Value?.Entry is { } current && !_completion.Task.IsCompleted) {
                if (ReferenceEquals(current, this))
                    throw new InvalidOperationException("任务不能在自己的业务回调内等待自身结束。请先退出回调，再由调用方等待 Completion。");
                if (current._background is { } queue && ReferenceEquals(queue, _background))
                    throw new InvalidOperationException("后台任务不能在同一个串行队列中等待未完成的计划。请在当前回调退出后等待，或直接调用子业务方法。");
                if (MutexKey is not null && current.MutexKey == MutexKey && _waits is { } devices
                    && ReferenceEquals(current._waits, devices))
                    throw new InvalidOperationException("持有设备期间不能等待同一互斥键的其他任务结束，请退出当前业务后再等待。");
                // 定点和 Quartz 都有并发上限。同池所有工作线程同时等一个排队任务时，即使图中没有环也无法推进。
                if (_waits is { } graph && ReferenceEquals(current._waits, graph)
                    && current.ExecutorPool == ExecutorPool && NeedsWorker)
                    throw new InvalidOperationException("不能在同一执行器的业务回调里等待尚未开始或已暂停的计划。请退出回调后再等待。");
            }
            return _completion.Task;
        }
    }

    /// <summary>计划级令牌，供执行器取消排队和后续触发。执行器还可以为每轮叠加 Host 停止、运行超时等条件。</summary>
    internal CancellationToken Token { get; }

    /// <summary>Quartz 末轮结束、提前失败或取消时完成。末次触发被跳过时由统一巡检服务补发信号。</summary>
    internal Task<ScheduledTaskState> QuartzDone => _quartzDone.Task;

    /// <summary>唤醒已经到达分发作业的触发请求。登记失败时，作业只退出，不执行业务。</summary>
    /// <param name="accepted">调度器已确认保存本次作业和触发器时为 true。</param>
    internal void ConfirmQuartzRegistration(bool accepted) => _quartzAccepted!.TrySetResult(accepted);

    /// <summary>每次登记生成的唯一触发器名称。即使业务 ID 相同，旧的执行请求也不能命中新计划。</summary>
    internal string RegistrationId { get; } = Guid.NewGuid().ToString("N");

    /// <summary>巡检确认没有待分发或运行中的触发实例后，尝试结束失去触发来源的计划。</summary>
    /// <param name="failure">调度器故障时提供异常。末轮被跳过或否决时传 null。</param>
    internal void CompleteFromMonitor(Exception? failure = null) {
        lock (_gate) {
            if (_running || _ending || _cancellation is not null) return;
            if (failure is not null) _quartzDone.TrySetException(failure);
            else _quartzDone.TrySetResult(ScheduledTaskState.Skipped);
        }
    }

    /// <summary>停止等待中的计划，或请求正在执行的业务协作退出。调用本方法不会阻塞到业务结束。</summary>
    /// <returns>首次请求返回 true。已经请求取消或已开始收尾时返回 false。</returns>
    public bool Cancel() {
        lock (_gate) {
            // Quartz 已决定终态后还要异步清理作业。这段时间仍占用 ID，但不再接受取消。
            if (_ending || _cancellation is not null || _quartzDone.Task.IsCompleted) return false;
            UpdateLocked(_snapshot with { State = ScheduledTaskState.Cancelling, NextRunTime = null,
                IsWaitingForMutex = false, NextRetryAt = null });
            // CancelAsync 同步标记令牌，用户注册的回调在锁外运行。完成前仍保留任务 ID。
            _cancellation = _stop.CancelAsync();
            if (!_running) _quartzDone.TrySetCanceled();
        }
        if (_cancellationWarningAfter is { } delay) _ = WarnIfStillCancellingAsync(delay);
        return true;
    }

    /// <summary>只观察真实的完成信号。业务先退出时 WaitAsync 自动释放定时器，超时不改变计划状态。</summary>
    /// <param name="delay">首次请求取消后允许的退出时间，使用所在 Host 的时钟。</param>
    /// <returns>计划结束或已记录一次告警后完成。</returns>
    private async Task WarnIfStillCancellingAsync(TimeSpan delay) {
        try { await _completion.Task.WaitAsync(delay, _clock).ConfigureAwait(false); }
        catch (TimeoutException) {
            if (!_completion.Task.IsCompleted) TaskLog.CancellationDelayed(_logger, Snapshot, delay);
        }
    }

    /// <summary>内置队列识别资源申请委托，设备忙时继续取下一项。普通计划沿用直接执行路径。</summary>
    internal Func<CancellationToken, Task> QueueWork => MutexKey is null
        ? RunPreparedAsync : new WorkAdmission(AcquireForQueueAsync, RunPreparedAsync).RunAsync;

    /// <summary>后台与定点队列在实际进入业务前申请设备，不把等待时间算入业务耗时。</summary>
    /// <param name="token">队列合并的计划取消和 Host 停止信号。</param>
    private ValueTask<IDisposable> AcquireForQueueAsync(CancellationToken token) =>
        AcquireDeviceAsync(MutexKey!, null, token);

    /// <summary>执行普通计划或已经取得设备的队列计划。队列负责在跳过、失败或结束后释放设备。</summary>
    /// <param name="token">本次执行的取消令牌。</param>
    private Task RunPreparedAsync(CancellationToken token) => ExecuteRoundAsync(null, token);

    /// <summary>接收定点执行器确认的每日迟到跳过，不依赖可能被丢弃或延迟的业务通知队列。</summary>
    internal void RecordDailySkip() {
        lock (_gate) {
            if (!_ending) UpdateLocked(TaskMetrics.SkipDaily(_snapshot));
        }
    }

    /// <summary>按需取得设备的独占访问权。没有设置互斥键的任务直接进入业务，不分配等待凭据。</summary>
    /// <param name="context">Quartz 本次触发的上下文，后台和定点执行器传空。</param>
    /// <param name="token">等待设备期间仍响应整条计划、Host 或 Quartz 中断。</param>
    /// <returns>本轮业务及所有重试都退出、设备已释放时完成。</returns>
    private Task RunAsync(IJobExecutionContext? context, CancellationToken token) =>
        MutexKey is { } key ? RunExclusiveAsync(key, context, token) : ExecuteRoundAsync(context, token);

    /// <summary>Quartz 的执行上下文只在本轮有效。等待设备时保留该上下文，并允许暂停撤销尚未开始的业务。</summary>
    /// <param name="key">当前 Host 内共用的设备键。</param>
    /// <param name="context">Quartz 本轮触发信息。</param>
    /// <param name="token">计划或 Quartz 的中断令牌。</param>
    private async Task RunExclusiveAsync(string key, IJobExecutionContext? context, CancellationToken token) {
        using var pending = CancellationTokenSource.CreateLinkedTokenSource(token);
        lock (_gate) {
            _pendingDevice = pending;
            if (_paused) pending.Cancel();
        }
        try {
            using var lease = await AcquireDeviceAsync(key, context, pending.Token).ConfigureAwait(false);
            await ExecuteRoundAsync(context, pending.Token).ConfigureAwait(false);
        } catch (OperationCanceledException) when (pending.IsCancellationRequested && !token.IsCancellationRequested) {
            // 暂停只跳过尚未进入业务的这个触发，恢复后使用下一次真实排期。
            lock (_gate) {
                if (_cancellation is not null) throw;
                // 末次跳过由 FinishPlan 统一计数，避免在这里重复累加。
                UpdateLocked(_snapshot with { IsWaitingForMutex = false,
                    SkippedCount = _snapshot.SkippedCount + (context?.NextFireTimeUtc is null ? 0 : 1),
                    NextRunTime = _paused ? null : context?.NextFireTimeUtc });
                if (context?.NextFireTimeUtc is null) _quartzDone.TrySetResult(ScheduledTaskState.Skipped);
            }
        } finally {
            lock (_gate) _pendingDevice = null;
        }
    }

    /// <summary>等设备的期限独立于业务期限。取消不计失败，等待图拒绝和超时单独计入分发失败。</summary>
    /// <param name="key">当前设备键。</param>
    /// <param name="context">定点及后台队列传空。Quartz 使用它更新下一轮触发时间。</param>
    /// <param name="token">执行器提供的中断令牌。</param>
    /// <returns>独占本轮设备的凭据，未进入业务就跳过时也需要释放。</returns>
    private async ValueTask<IDisposable> AcquireDeviceAsync(string key, IJobExecutionContext? context, CancellationToken token) {
        TaskWaitGraph graph;
        TimeSpan? limit;
        lock (_gate) {
            token.ThrowIfCancellationRequested();
            if (_ending || _cancellation is not null || QuartzDone.IsCompleted)
                throw new OperationCanceledException(token);
            graph = _waits!;
            limit = _snapshot.Schedule.MutexTimeout;
            if (context is not null) {
                _running = true;
                _next = context.NextFireTimeUtc?.ToUniversalTime();
            }
        }
        using var deadline = limit is { } duration ? new CancellationTokenSource(duration, _clock) : null;
        using var linked = deadline is null ? null : CancellationTokenSource.CreateLinkedTokenSource(token, deadline.Token);
        try {
            var requested = _clock.GetTimestamp();
            var acquire = graph.AcquireAsync(this, key, linked?.Token ?? token);
            if (!acquire.IsCompleted) {
                lock (_gate) {
                    // 暂停或取消可能恰好发生在设备入队与此处发布状态之间，不能覆盖已生效的控制结果。
                    if (!_paused && _cancellation is null && !token.IsCancellationRequested)
                        UpdateLocked(_snapshot with { State = ScheduledTaskState.Waiting,
                            IsWaitingForMutex = true, NextRunTime = _next });
                }
            }
            try {
                var lease = await acquire.ConfigureAwait(false);
                _mutexWait = _clock.GetElapsedTime(requested);
                if (context is not null) {
                    try { await CheckDevicePauseAsync(context, token).ConfigureAwait(false); }
                    catch {
                        lease.Dispose();
                        throw;
                    }
                }
                // 内置队列还要等待业务名额。设备已经到手，此时仍是 Waiting，但不再计入设备等待数。
                if (context is null) {
                    lock (_gate) {
                        if (_snapshot.IsWaitingForMutex) UpdateLocked(_snapshot with { IsWaitingForMutex = false });
                    }
                }
                return lease;
            }
            catch (OperationCanceledException error) when (deadline?.IsCancellationRequested == true && !token.IsCancellationRequested) {
                throw new TimeoutException($"等待设备“{key}”超过 {limit}。", error);
            }
        } catch (Exception error) when (error is not OperationCanceledException) {
            lock (_gate) {
                UpdateLocked(_snapshot with {
                    IsWaitingForMutex = false,
                    NextRunTime = _paused || _cancellation is not null ? null : _next,
                    DispatchFailureCount = _snapshot.DispatchFailureCount + 1,
                    FailureCount = _snapshot.FailureCount + 1,
                    ConsecutiveFailures = _snapshot.ConsecutiveFailures + 1,
                    LastError = error
                });
            }
            TaskLog.DispatchFailed(_logger, Snapshot.Id, error);
            throw;
        }
    }

    /// <summary>为所有执行器统一记录一轮业务的开始、结束和失败。只在确定要进入业务代码后增加执行次数。</summary>
    /// <param name="context">Quartz 本轮触发信息，后台、单次和每日任务传 null。</param>
    /// <param name="token">执行器提供的取消令牌。创建超时令牌后仍保留它，用于区分外部中断与单轮到期。</param>
    /// <returns>完成时已更新本轮统计，后续是否继续由对应执行器决定。</returns>
    /// <exception cref="OperationCanceledException">本轮已收到取消请求，或计划正在收尾，不能再进入业务代码。</exception>
    /// <exception cref="InvalidOperationException">业务内部的操作单独取消，原始取消异常保存在 InnerException 中。</exception>
    /// <exception cref="TimeoutException">业务响应单轮运行期限并退出，计划本身未收到取消请求。</exception>
    private async Task ExecuteRoundAsync(IJobExecutionContext? context, CancellationToken token) {
        Func<IJobExecutionContext?, CancellationToken, Task> work;
        TimeSpan? timeout;
        TaskRetryPolicy? retry;
        long priorRetries;
        lock (_gate) {
            token.ThrowIfCancellationRequested();
            if (_ending || _cancellation is not null || _quartzDone.Task.IsCompleted)
                throw new OperationCanceledException(token);
            _pendingDevice = null;
            _running = true;
            work = _work!;
            timeout = _snapshot.Schedule.EffectiveRunTimeout;
            retry = _snapshot.Schedule.Retry;
            priorRetries = _snapshot.RetryCount;
            var due = context is null ? _next : context.ScheduledFireTimeUtc;
            var now = _clock.GetUtcNow();
            _next = context?.NextFireTimeUtc?.ToUniversalTime();
            UpdateLocked(TaskMetrics.StartRun(_snapshot, now, _paused ? null : _next) with {
                LastMutexWait = _mutexWait,
                LastStartDelay = due is null ? null : now > due.Value ? now - due.Value : TimeSpan.Zero
            });
        }

        Exception? failure = null;
        var scopeOnly = false;
        var started = _clock.GetTimestamp();
        using var scope = new ExecutionScope(this).Enter();
        try {
            if (timeout is { } limit) {
                // 限制本轮业务，保留整条计划的令牌供后续轮次使用。必须等业务真正退出才回收执行位置。
                using var deadline = new CancellationTokenSource(limit, _clock);
                using var run = CancellationTokenSource.CreateLinkedTokenSource(token, deadline.Token);
                try { await InvokeAsync(work, context, retry, run.Token).ConfigureAwait(false); }
                catch (OperationCanceledException error) when (deadline.IsCancellationRequested && !token.IsCancellationRequested) {
                    throw new TimeoutException($"任务单轮执行超过 {limit}。", error);
                }
            } else {
                await InvokeAsync(work, context, retry, token).ConfigureAwait(false);
            }
        } catch (TaskManagementCenter.ScopeFailure error) {
            scopeOnly = error.Business is null or OperationCanceledException;
            lock (_gate) _snapshot = _snapshot with { ScopeError = error.InnerException };
            // 退出重试循环之后才还原原始异常。释放失败不能让一次已成功的写操作再执行一遍。
            failure = error.Business is null or OperationCanceledException ? error.InnerException! : error.Business;
            if (failure is OperationCanceledException) failure = error;
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
        } catch (OperationCanceledException error) when (!token.IsCancellationRequested) {
            // 业务自己的超时或取消不能让队列把整条计划标为已取消。保留原异常，按普通失败走通知和停止策略。
            failure = new InvalidOperationException("业务操作已取消，但本轮任务未收到取消请求。", error);
            throw failure;
        } catch (Exception error) {
            if (error is not OperationCanceledException) failure = error;
            throw;
        } finally {
            lock (_gate) {
                // Quartz 必须等到外层同时审查异常和取消请求后才释放运行标记。
                if (context is null) _running = false;
                // 本轮已退出，是否继续由执行器决定，整条计划的终态在 FinishAsync 发布。
                var state = _cancellation is not null ? ScheduledTaskState.Cancelling
                    : _paused ? ScheduledTaskState.Paused : ScheduledTaskState.Waiting;
                var cancelled = token.IsCancellationRequested || _cancellation is not null;
                var finished = _metrics.FinishRun(_snapshot, state, _clock.GetUtcNow(), _clock.GetElapsedTime(started),
                    failure, cancelled);
                _history!.AddRun(finished, failure, cancelled, finished.RetryCount - priorRetries);
                // 在归还设备前更新熔断状态，避免已排队的下一位在状态生效前进入驱动。
                if (MutexKey is { } key && !scopeOnly && (!cancelled || failure is not null))
                    _waits!.ReportCommunication(key, failure);
                UpdateLocked(finished);
            }
            // 即使计划允许失败后继续，也要保留本轮的异常。调用外部日志提供程序时不能持有状态锁。
            if (failure is not null) TaskLog.RunFailed(_logger, Snapshot, failure);
        }
    }

    /// <summary>在同一轮的设备互斥范围和超时期限内执行。只重试明确的通信异常，保留 Quartz 原生作业指令。</summary>
    /// <param name="work">每次尝试调用的业务入口。类型化作业每次尝试独立创建和释放作用域。</param>
    /// <param name="context">本轮 Quartz 上下文，非 Quartz 执行器传空。</param>
    /// <param name="retry">单轮额外尝试的上限与退避间隔，null 时直接调用一次。</param>
    /// <param name="token">业务调用与等待间隔共用的令牌，涵盖执行器取消和单轮超时。</param>
    /// <returns>业务成功时结束，最后一次失败直接交回原有的失败通知和停止策略。</returns>
    private async Task InvokeAsync(Func<IJobExecutionContext?, CancellationToken, Task> work,
        IJobExecutionContext? context, TaskRetryPolicy? retry, CancellationToken token) {
        if (retry is null) {
            await work(context, token).ConfigureAwait(false);
            return;
        }
        var delay = retry.Delay;
        for (var attempt = 0; ; attempt++) {
            try {
                await work(context, token).ConfigureAwait(false);
                return;
            } catch (Exception error) when (attempt < retry.MaxRetries && !token.IsCancellationRequested
                && error is IOException or System.Net.Sockets.SocketException or TimeoutException) {
                lock (_gate) {
                    if (_cancellation is not null) throw;
                    UpdateLocked(_snapshot with { NextRetryAt = _clock.GetUtcNow() + delay });
                }
                TaskLog.RetryScheduled(_logger, Snapshot.Id, attempt + 1, delay, error);
                await Task.Delay(delay, _clock, token).ConfigureAwait(false);
                lock (_gate) {
                    token.ThrowIfCancellationRequested();
                    if (_cancellation is not null) throw new OperationCanceledException(Token);
                    UpdateLocked(_snapshot with { RetryCount = _snapshot.RetryCount + 1, NextRetryAt = null });
                }
                if (retry.MaxDelay is { } cap) delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, cap.Ticks));
            }
        }
    }

    /// <summary>执行一轮 Quartz 作业。末轮结束、取消或命中失败停止策略时，通知中心可以删除作业。</summary>
    /// <param name="context">当前触发上下文。NextFireTimeUtc 为空表示 Quartz 已经没有下一次触发时间。</param>
    /// <param name="token">Quartz 为本轮提供的中断令牌，与整条计划的 Token 合并后传给业务。</param>
    /// <returns>本轮分发结束。若仍有下一轮且允许继续，QuartzDone 会保持等待。</returns>
    internal async ValueTask RunQuartzAsync(IJobExecutionContext context, CancellationToken token) {
        if (!await _quartzAccepted!.Task.ConfigureAwait(false) || QuartzDone.IsCompleted) return;
        await RefreshPauseOnDispatchAsync(context, token).ConfigureAwait(false);
        var last = context.NextFireTimeUtc is null;
        var stopOnFailure = Snapshot.Schedule is TaskSchedule.Cron { StopOnFailure: true }
            or TaskSchedule.Interval { StopOnFailure: true };
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(Token, token);
        Exception? failure = null;
        try {
            await RunAsync(context, linked.Token).ConfigureAwait(false);
        } catch (OperationCanceledException) when (linked.IsCancellationRequested) {
            // 在 finally 的同一临界区发布取消，避免 Cancel 抢先覆盖业务故障。
        } catch (Exception error) {
            failure = error;
            // 不能把已达到保护上限的立即重试指令原样交还，否则 Quartz 仍会再次分发并阻碍清理。
            // 句柄保留业务抛出的原异常，监听器可以通过 InnerException 查到这次重试请求。
            if (error is JobExecutionException { RefireImmediately: true }) {
                var snapshot = Snapshot;
                if (linked.IsCancellationRequested || snapshot.ConsecutiveFailures >= snapshot.Schedule.MaxConsecutiveFailures)
                    throw new JobExecutionException("计划已取消或连续失败达到上限，停止立即重试。", error) {
                        UnscheduleFiringTrigger = true
                    };
            }
            // 将原始作业异常交回 Quartz，监听器、立即重试和停止指令均由原生执行链处理。
            throw;
        } finally {
            lock (_gate) {
                _running = false;
                var cancelled = _cancellation is not null || linked.IsCancellationRequested;
                var instruction = failure as JobExecutionException;
                // 显式设置的连续失败上限也约束原生立即重试，避免故障设备在一次触发内无限重试。
                var exhausted = _snapshot.ConsecutiveFailures >= _snapshot.Schedule.MaxConsecutiveFailures;
                var retry = instruction?.RefireImmediately == true && !cancelled && !exhausted;
                if (failure is not null && !retry && (cancelled || last || stopOnFailure || exhausted
                    || instruction is { UnscheduleAllTriggers: true } or { UnscheduleFiringTrigger: true }))
                    _quartzDone.TrySetException(failure);
                else if (cancelled) _quartzDone.TrySetCanceled();
                else if (last && !retry) _quartzDone.TrySetResult(ScheduledTaskState.Succeeded);
            }
        }
    }

    /// <summary>在重试耗尽后记录资源清理错误，保留原业务异常和轮次统计。</summary>
    /// <param name="error">最后一次清理尝试产生的异常。</param>
    internal void RecordCleanupFailure(Exception error) {
        lock (_gate) _snapshot = _snapshot with { CleanupError = error };
    }

    /// <summary>停止接收执行请求，解除外部令牌注册，等待取消回调，再发布最终快照并释放 ID。</summary>
    /// <param name="state">执行器报告的计划结果。若已经请求取消且没有终止错误，最终按 Cancelled 记录。</param>
    /// <param name="error">导致计划终止的异常。若本轮已经记录相同异常对象，则只保留一次失败计数。</param>
    /// <param name="remove">由中心提供的移除操作。在通知 Completion 的等待者之前调用，以便他们放心复用 ID。</param>
    /// <returns>完成时已释放取消资源，旧句柄仍可读取最终结果。</returns>
    internal async Task FinishAsync(ScheduledTaskState state, Exception? error, Action remove) {
        Task? cancellation;
        lock (_gate) {
            _ending = true;
            _work = null;
            _history = null;
            _background = null;
            _waits = null;
            _changes = null;
            _queue = null;
            _queueLifetime = null;
            _scheduler = null;
            cancellation = _cancellation;
        }
        await _external.DisposeAsync().ConfigureAwait(false);
        if (cancellation is not null) {
            try { await cancellation.ConfigureAwait(false); }
            catch (Exception ex) { TaskLog.CancellationFailed(_logger, Snapshot.Id, ex); }
            if (error is null) state = ScheduledTaskState.Cancelled;
        }
        _stop.Dispose();
        bool newFailure;
        TaskSnapshot final;
        lock (_gate) {
            final = _snapshot = TaskMetrics.FinishPlan(_snapshot, WithoutCallbacks(_snapshot.Schedule),
                state, error, out newFailure);
        }
        // 同一业务异常只写一次错误日志，结束记录仍包含完整计数。
        TaskLog.Finished(_logger, final, newFailure ? error : null);
        remove();
        _completion.TrySetResult(final);
    }

    /// <summary>仅清除完成快照内的通知委托，保留时区和超时等规则。执行器仍使用原始选项派发已入队的通知。</summary>
    /// <param name="schedule">登记时的完整规则，可能有捕获窗口或设备服务的委托。</param>
    /// <returns>适合长期持有的规则副本，不修改调用方提供的对象。</returns>
    internal static TaskSchedule WithoutCallbacks(TaskSchedule schedule) => schedule switch {
        TaskSchedule.Once { Options: { } options } once => once with { Options = options with {
            OnFailure = null, OnFailureAsync = null, OnSkipped = null, OnSkippedAsync = null
        } },
        TaskSchedule.Daily { Options: { } options } daily => daily with { Options = options with {
            OnFailure = null, OnFailureAsync = null, OnSkipped = null, OnSkippedAsync = null
        } },
        _ => schedule
    };
}
