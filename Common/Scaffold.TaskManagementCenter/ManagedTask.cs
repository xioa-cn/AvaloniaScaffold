using Microsoft.Extensions.Logging;
using Quartz;

namespace Scaffold.TaskManagementCenter;

/// <summary>一次登记对应一个句柄。委托只保留到计划结束，旧句柄不会引用后来登记的同名任务。</summary>
internal sealed class ManagedTask : ITaskHandle {
    private readonly Lock _gate = new();
    private readonly TimeProvider _clock;
    private readonly CancellationTokenSource _stop = new();
    private readonly CancellationTokenRegistration _external;
    private readonly TaskCompletionSource<TaskSnapshot> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _quartzDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Func<IJobExecutionContext?, CancellationToken, Task>? _work;
    private TaskSnapshot _snapshot;
    private Task? _cancellation;
    private bool _running;
    private bool _ending;

    internal ManagedTask(string id, TaskSchedule schedule, Func<IJobExecutionContext?, CancellationToken, Task> work,
        TimeProvider clock, CancellationToken lifetime) {
        _clock = clock;
        Token = _stop.Token;
        _work = work;
        _snapshot = new(id, schedule, ScheduledTaskState.Waiting, clock.GetUtcNow());
        _external = lifetime.UnsafeRegister(static state => ((ManagedTask)state!).Cancel(), this);
    }

    public TaskSnapshot Snapshot { get { lock (_gate) return _snapshot; } }
    public Task<TaskSnapshot> Completion => _completion.Task;
    internal CancellationToken Token { get; }
    internal Task QuartzDone => _quartzDone.Task;
    // 同名任务重建时，迟到的旧触发器不能命中新委托。
    internal string RegistrationId { get; } = Guid.NewGuid().ToString("N");

    public bool Cancel() {
        lock (_gate) {
            if (_ending || _cancellation is not null) return false;
            _snapshot = _snapshot with { State = ScheduledTaskState.Cancelling };
            // CancelAsync 同步标记令牌，用户注册的回调在锁外运行。完成前仍保留任务 ID。
            _cancellation = _stop.CancelAsync();
            if (!_running) _quartzDone.TrySetCanceled();
            return true;
        }
    }

    /// <summary>每次真正进入业务代码时才计数。重复任务的单轮失败和整个计划结束分别处理。</summary>
    internal Task RunAsync(CancellationToken token) => RunAsync(null, token);

    private async Task RunAsync(IJobExecutionContext? context, CancellationToken token) {
        Func<IJobExecutionContext?, CancellationToken, Task> work;
        lock (_gate) {
            token.ThrowIfCancellationRequested();
            if (_ending || _cancellation is not null || _quartzDone.Task.IsCompleted)
                throw new OperationCanceledException(token);
            _running = true;
            work = _work!;
            _snapshot = _snapshot with {
                State = ScheduledTaskState.Running, LastStartedAt = _clock.GetUtcNow(), RunCount = _snapshot.RunCount + 1
            };
        }

        Exception? failure = null;
        try {
            await work(context, token).ConfigureAwait(false);
        } catch (OperationCanceledException error) when (token.IsCancellationRequested && !Token.IsCancellationRequested
            && Snapshot.Schedule is TaskSchedule.Daily { Options.RunTimeout: not null }) {
            // 每日调度器可以在单轮超时后继续排期，不能等整条计划结束才记录失败。
            // 交给定点执行器同一异常，保留其停止策略和失败通知。
            failure = new TimeoutException("每日任务执行超时。", error);
            throw failure;
        } catch (Exception error) {
            if (error is not OperationCanceledException || !token.IsCancellationRequested) failure = error;
            throw;
        } finally {
            lock (_gate) {
                _running = false;
                _snapshot = _snapshot with {
                    State = _cancellation is null ? ScheduledTaskState.Waiting : ScheduledTaskState.Cancelling,
                    LastFinishedAt = _clock.GetUtcNow(),
                    FailureCount = _snapshot.FailureCount + (failure is null ? 0 : 1),
                    LastError = failure ?? _snapshot.LastError
                };
                if (_cancellation is not null) _quartzDone.TrySetCanceled();
            }
        }
    }

    // Quartz 的 ScheduleJob 只代表登记成功。最后一轮返回或整条计划取消后才能完成句柄。
    internal async ValueTask RunQuartzAsync(IJobExecutionContext context, CancellationToken token, ILogger logger) {
        var last = context.NextFireTimeUtc is null;
        var stopOnFailure = Snapshot.Schedule is TaskSchedule.Cron { StopOnFailure: true }
            or TaskSchedule.Interval { StopOnFailure: true };
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(Token, token);
        try {
            await RunAsync(context, linked.Token).ConfigureAwait(false);
            if (last) _quartzDone.TrySetResult();
        } catch (OperationCanceledException) when (linked.IsCancellationRequested) {
            _quartzDone.TrySetCanceled();
        } catch (Exception error) {
            logger.LogError(error, "Quartz 任务 {TaskId} 本轮执行失败。", Snapshot.Id);
            if (last || stopOnFailure) _quartzDone.TrySetException(error);
        }
    }

    internal async Task FinishAsync(ScheduledTaskState state, Exception? error, Action remove, ILogger logger) {
        Task? cancellation;
        lock (_gate) {
            _ending = true;
            _work = null;
            cancellation = _cancellation;
        }
        await _external.DisposeAsync().ConfigureAwait(false);
        if (cancellation is not null) {
            try { await cancellation.ConfigureAwait(false); }
            catch (Exception ex) { logger.LogError(ex, "任务 {TaskId} 的取消回调失败。", Snapshot.Id); }
            if (error is null) state = ScheduledTaskState.Cancelled;
        }
        _stop.Dispose();
        lock (_gate) {
            // 队列可能将委托的取消异常转换成超时，或在进入委托前就出现调度错误。
            _snapshot = _snapshot with {
                State = state, LastError = error ?? _snapshot.LastError,
                FailureCount = error is null || ReferenceEquals(error, _snapshot.LastError)
                    ? _snapshot.FailureCount : _snapshot.FailureCount + 1
            };
        }
        remove();
        _completion.TrySetResult(Snapshot);
    }
}
