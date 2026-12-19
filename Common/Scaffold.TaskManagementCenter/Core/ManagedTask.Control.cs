using Quartz;
using Scaffold.DependencyInjection.Background;

namespace Scaffold.TaskManagementCenter;

/// <summary>句柄的等待、排期与暂停控制。所有调度器引用只保留到本次登记开始收尾。</summary>
internal sealed partial class ManagedTask {
    /// <summary>向中心的订阅者发送状态快照，收尾时由活动表负责发布最后一条。</summary>
    private TaskChanges? _changes;

    /// <summary>跨计划等待检查只跟踪本中心的回调，句柄结束后不再引用其他活动任务。</summary>
    private TaskWaitGraph? _waits;

    /// <summary>实际接受 Background、Once 或 Daily 的队列。</summary>
    private IWorkPauseControl? _queue;

    /// <summary>定位队列中的原始计划，不以可复用的业务 ID 为键。</summary>
    private Task? _queueLifetime;

    /// <summary>接受 Interval 或 Cron 的 Quartz 实例。</summary>
    private IScheduler? _scheduler;

    /// <summary>只对本次登记的唯一触发器执行暂停和恢复。</summary>
    private TriggerKey? _trigger;

    /// <summary>执行器最近报告的下次时间。暂停时暂存，恢复后再显示。</summary>
    private DateTimeOffset? _next;

    /// <summary>后续触发已暂停。若 Quartz 正在执行业务，当前轮退出前快照仍显示 Running。</summary>
    private bool _paused;

    /// <summary>Quartz 从申请设备到进入业务之前可撤销本次分发。进入业务后清空，不打断在途通信。</summary>
    private CancellationTokenSource? _pendingDevice;

    /// <summary>同一句柄只允许一个控制请求在途，避免并发暂停和恢复互相覆盖。</summary>
    private bool _changing;

    /// <summary>本次登记所属的执行池，收尾时释放队列引用不影响等待图中的身份。</summary>
    internal TaskWaitGraph.Pool ExecutorPool { get; }

    /// <summary>登记时固定的设备键。等待图可直接读取，无需在图锁内获取句柄锁。</summary>
    internal string? MutexKey { get; }

    /// <summary>等待或暂停中的计划还需要执行位置。图遍历时只读不可变快照，避免在图锁内再获取句柄锁。</summary>
    internal bool NeedsWorker => !Volatile.Read(ref _running) &&
        Volatile.Read(ref _snapshot).State is ScheduledTaskState.Waiting or ScheduledTaskState.Paused;

    /// <summary>已经释放 ID 的目标无需再沿等待链检查。</summary>
    internal bool IsCompleted => _completion.Task.IsCompleted;

    /// <summary>仅返回正在同一中心执行业务的调用者，不让其他 Host 的任务进入当前等待图。</summary>
    /// <param name="graph">目标所属中心的等待图。</param>
    /// <returns>当前正在执行的计划，或表示外部调用的 null。</returns>
    internal static ManagedTask? CurrentFor(TaskWaitGraph graph) =>
        CurrentExecution.Value?.Entry is { } current && ReferenceEquals(current._waits, graph) ? current : null;

    /// <inheritdoc/>
    public async Task<TaskSnapshot> WaitAsync(CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        var completion = Completion;
        using var dependency = !completion.IsCompleted ? _waits?.Reserve([this]) : null;
        return await completion.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>持有句柄锁时替换快照并按同一顺序写入订阅缓冲。</summary>
    /// <param name="snapshot">即将生效的完整快照。</param>
    private void UpdateLocked(TaskSnapshot snapshot) {
        _snapshot = snapshot;
        _changes?.Publish(snapshot);
    }

    /// <summary>记录实际排期时间。每日计划直接使用定点队列的时区、夏令时和跨日计算结果。</summary>
    /// <param name="next">调度器给出的首次或下次触发时间。</param>
    internal void ReportNextRun(DateTimeOffset next) {
        lock (_gate) {
            if (_ending || _cancellation is not null || QuartzDone.IsCompleted) return;
            _next = next.ToUniversalTime();
            if (!_paused && _snapshot.NextRunTime != _next) UpdateLocked(_snapshot with { NextRunTime = _next });
        }
    }

    /// <summary>绑定排队计划的控制入口。</summary>
    /// <param name="queue">登记使用的队列。</param>
    /// <param name="lifetime">队列返回的原始完成任务。</param>
    internal void AttachQueue(IWorkPauseControl queue, Task lifetime) {
        lock (_gate) {
            _queue = queue;
            _queueLifetime = lifetime;
        }
    }

    /// <summary>首次触发前保存 Quartz 实际接受的触发器和首次时间。</summary>
    /// <param name="scheduler">接受本次计划的调度器。</param>
    /// <param name="trigger">本次登记的唯一触发器键。</param>
    /// <param name="first">由 ScheduleJob 返回的第一轮时间。</param>
    internal void AttachQuartz(IScheduler scheduler, TriggerKey trigger, DateTimeOffset first) {
        lock (_gate) {
            _scheduler = scheduler;
            _trigger = trigger;
        }
        ReportNextRun(first);
    }

    /// <summary>巡检发现共享调度器暂停、恢复或跳过触发时，校正本地排期。查询期间若发生了新变化，丢弃旧结果。</summary>
    /// <param name="before">本次查询开始前的快照，用于判断查询结果是否过期。</param>
    /// <param name="paused">调度器内该触发器实际的暂停状态。</param>
    /// <param name="next">存储中下一次触发的 UTC 时间。</param>
    internal void SyncQuartz(TaskSnapshot before, bool paused, DateTimeOffset? next) {
        lock (_gate) {
            if (!ReferenceEquals(before, _snapshot) || _changing || (_running && _pendingDevice is null) || _ending
                || _cancellation is not null || QuartzDone.IsCompleted) return;
            _next = next?.ToUniversalTime();
            if (_paused != paused || !paused && _snapshot.NextRunTime != _next) SetPauseLocked(paused);
        }
    }

    /// <inheritdoc/>
    public Task<bool> PauseAsync(CancellationToken cancellationToken = default) => ChangePauseAsync(true, cancellationToken);

    /// <inheritdoc/>
    public Task<bool> ResumeAsync(CancellationToken cancellationToken = default) => ChangePauseAsync(false, cancellationToken);

    /// <summary>先让执行器改变真实排期，再更新快照。已取消或收尾的计划不能被迟到的控制请求重新激活。</summary>
    /// <param name="pause">true 暂停，false 恢复。</param>
    /// <param name="token">等待调度器响应的取消令牌。</param>
    /// <returns>执行器已完成本次状态转换时为 true。</returns>
    private async Task<bool> ChangePauseAsync(bool pause, CancellationToken token) {
        token.ThrowIfCancellationRequested();
        IScheduler? scheduler;
        TriggerKey? trigger;
        IWorkPauseControl? queue;
        Task? lifetime;
        long round;
        lock (_gate) {
            if (_changing || _ending || _cancellation is not null || QuartzDone.IsCompleted) return false;
            if (_scheduler is null && _paused == pause) return false;
            scheduler = _scheduler;
            trigger = _trigger;
            queue = _queue;
            lifetime = _queueLifetime;
            round = _snapshot.RunCount;
            _changing = true;
        }
        try {
            DateTimeOffset? next = null;
            var changed = false;
            if (scheduler is not null && trigger is not null) {
                var state = await scheduler.GetTriggerState(trigger, token).ConfigureAwait(false);
                if (state is TriggerState.None or TriggerState.Complete or TriggerState.Error) return false;
                // 共享调度器可能被其他模块操作。以触发器的实际状态判断是否需要发送命令。
                changed = (state == TriggerState.Paused) != pause;
                if (changed) {
                    if (pause) await scheduler.PauseTrigger(trigger, token).ConfigureAwait(false);
                    else await scheduler.ResumeTrigger(trigger, token).ConfigureAwait(false);
                    state = await scheduler.GetTriggerState(trigger, token).ConfigureAwait(false);
                    if (state is TriggerState.None or TriggerState.Complete or TriggerState.Error) return false;
                }
                var actual = state == TriggerState.Paused;
                changed &= actual == pause;
                pause = actual;
                if (!actual) next = (await scheduler.GetTrigger(trigger, token).ConfigureAwait(false))?.NextFireTimeUtc;
            } else {
                if (queue is null || lifetime is null || !queue.TrySetPaused(lifetime, pause)) return false;
                // 已过期的工作在重新入队后可能立即执行完。保留队列返回的结果，不能再写回 Waiting。
                lock (_gate) {
                    if (!_ending && _cancellation is null && !lifetime.IsCompleted) SetPauseLocked(pause);
                }
                return true;
            }

            lock (_gate) {
                if (_ending || _cancellation is not null || QuartzDone.IsCompleted) return false;
                if (!pause && round == _snapshot.RunCount) _next = next?.ToUniversalTime();
                if (_paused != pause || !pause && _snapshot.NextRunTime != _next) SetPauseLocked(pause);
                return changed;
            }
        } finally {
            lock (_gate) _changing = false;
        }
    }

    /// <summary>已暂停的计划再次进入分发时，判断是外部恢复还是暂停前已取走的轮次。查询期间的新状态优先。</summary>
    /// <param name="context">本轮真实的触发器及后续排期。</param>
    /// <param name="token">Quartz 执行令牌。</param>
    /// <returns>校准结束。临时查询失败保留原缓存，由巡检继续校正。</returns>
    private async ValueTask RefreshPauseOnDispatchAsync(IJobExecutionContext context, CancellationToken token) {
        TaskSnapshot before;
        IScheduler scheduler;
        lock (_gate) {
            if (!_paused || _scheduler is null || _ending || _cancellation is not null) return;
            scheduler = _scheduler;
            before = _snapshot;
        }
        try {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token, Token);
            deadline.CancelAfter(TimeSpan.FromSeconds(5));
            var state = await scheduler.GetTriggerState(context.Trigger.Key, deadline.Token).ConfigureAwait(false);
            // Quartz 4.9 对正在执行且已暂停的触发器优先报告 Paused，Executing 表示没有暂停。
            if (state is TriggerState.Normal or TriggerState.Blocked or TriggerState.Executing) {
                // 恢复命令可能尚未收到应答。真实触发已经发生时按最新存储状态执行，不能等待控制请求返回。
                lock (_gate) {
                    if (!ReferenceEquals(before, _snapshot) || !_paused || _ending || _cancellation is not null) return;
                    _next = context.NextFireTimeUtc?.ToUniversalTime();
                    SetPauseLocked(false);
                }
            }
        } catch (Exception error) {
            if (!Token.IsCancellationRequested && !token.IsCancellationRequested)
                TaskLog.InspectionFailed(_logger, before.Id, error);
        }
    }

    /// <summary>设备等待结束后核对共享调度器。暂停发生在上一次巡检之后时，也要在通信前撤销本轮。</summary>
    /// <param name="context">本轮的原始触发器，避免查询复用业务 ID 的其他登记。</param>
    /// <param name="token">本轮设备申请的令牌，暂停或取消可中止查询。</param>
    private async Task CheckDevicePauseAsync(IJobExecutionContext context, CancellationToken token) {
        TaskSnapshot before;
        IScheduler scheduler;
        lock (_gate) {
            if (!_snapshot.IsWaitingForMutex || _scheduler is null) return;
            before = _snapshot;
            scheduler = _scheduler;
        }
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        TriggerState state;
        try {
            state = await scheduler.GetTriggerState(context.Trigger.Key, deadline.Token).AsTask()
                .WaitAsync(deadline.Token).ConfigureAwait(false);
        } catch (OperationCanceledException error) when (!token.IsCancellationRequested) {
            throw new TimeoutException("取得设备后未能及时确认 Quartz 暂停状态，本轮不进入业务。", error);
        }
        if (state == TriggerState.Paused) {
            lock (_gate) {
                if (ReferenceEquals(before, _snapshot) && _cancellation is null) SetPauseLocked(true);
            }
        }
    }

    /// <summary>发布暂停或恢复状态。若原生作业仍在执行，等本轮返回后再呈现暂停。</summary>
    /// <param name="pause">执行器确认的暂停状态。</param>
    private void SetPauseLocked(bool pause) {
        _paused = pause;
        if (pause && _pendingDevice is { } waiting) _ = waiting.CancelAsync();
        UpdateLocked(_snapshot with {
            State = _snapshot.State == ScheduledTaskState.Running ? ScheduledTaskState.Running
                : pause ? ScheduledTaskState.Paused : ScheduledTaskState.Waiting,
            IsWaitingForMutex = !pause && _snapshot.IsWaitingForMutex,
            NextRunTime = pause ? null : _next
        });
    }
}
