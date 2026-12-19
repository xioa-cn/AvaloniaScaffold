using System.Runtime.CompilerServices;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quartz;

namespace Scaffold.TaskManagementCenter;

/// <summary>每个 Host 共用一个巡检定时器，检查 Cron 和 Interval 失去触发来源的情况。</summary>
/// <param name="clock">控制巡检节拍和队列的检查时间。判断计划是否还有下一次触发时使用 Quartz 自己的时钟。</param>
/// <param name="logger">记录单个计划的查询异常，其他计划仍可继续巡检。</param>
/// <remarks>
/// 正常结束、业务失败和取消仍由句柄直接通知中心。巡检处理末次跳过、触发器被否决或丢失及调度错误，
/// 不执行用户代码，不删除作业，也不依赖 Quartz 4.9 在 Native AOT 下无法使用的监听器反射检查。
/// </remarks>
internal sealed class TaskMonitorService(TimeProvider clock, ILogger<TaskMonitorService> logger) : BackgroundService {
    /// <summary>所有计划共用的检查节拍。暂停中的调度器恢复后，尚未确认的末次触发也按此间隔重查。</summary>
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);

    /// <summary>长期计划每 30 秒检查一次触发器，临近末次触发时缩短等待。</summary>
    private static readonly TimeSpan LookAhead = TimeSpan.FromSeconds(30);

    /// <summary>每轮检查的等待上限。存储可能忽略取消，超时后原查询继续占用实际查询名额。</summary>
    private static readonly TimeSpan InspectionTimeout = TimeSpan.FromSeconds(5);

    /// <summary>最多四条正常巡检，另外预留四个名额容纳超过期限还未真正结束的查询，禁止无限叠加后台查询。</summary>
    private readonly SemaphoreSlim _queries = new(8, 8);

    /// <summary>保护有序集合及其排序键。Quartz 查询始终在锁外执行，避免阻塞登记和取消。</summary>
    private readonly Lock _gate = new();

    /// <summary>按下次检查时间排序。同一时刻用登记标识区分不同计划，结束时可直接移除尚未到期的记录。</summary>
    private readonly SortedSet<Watch> _pending = new(Comparer<Watch>.Create((left, right) => {
        var order = left.CheckAt.CompareTo(right.CheckAt);
        return order != 0 ? order : string.CompareOrdinal(left.Entry.RegistrationId, right.Entry.RegistrationId);
    }));

    /// <summary>一次 Quartz 登记对应一条巡检记录。记录跟随原句柄，即使业务 ID 被复用也不会查询新触发器。</summary>
    /// <param name="owner">持有巡检队列的服务，在计划结束时负责移除记录。</param>
    /// <param name="entry">原始登记的句柄，巡检结果只发给它。</param>
    /// <param name="scheduler">实际接受这次登记的 Quartz 调度器。</param>
    /// <param name="trigger">包含唯一触发器键、时区和表达式的本次触发器。</param>
    private sealed class Watch(TaskMonitorService owner, ManagedTask entry, IScheduler scheduler, ITrigger trigger) : IDisposable {
        /// <summary>原始任务句柄，提供登记标识和完成信号。</summary>
        internal ManagedTask Entry { get; } = entry;

        /// <summary>用于查询存储中实际触发状态的调度器。</summary>
        internal IScheduler Scheduler { get; } = scheduler;

        /// <summary>用于在本地计算剩余触发时间的规则。</summary>
        internal ITrigger Trigger { get; } = trigger;

        /// <summary>下一次检查的 UTC 时刻。仅在记录离开集合后修改，避免破坏排序。</summary>
        internal DateTimeOffset CheckAt { get; set; }

        /// <summary>中心收到 QuartzDone 后立即解除巡检，无需等待下一个节拍。</summary>
        public void Dispose() {
            lock (owner._gate) owner._pending.Remove(this);
        }
    }

    /// <summary>登记成功后将 Quartz 计划加入巡检队列，首次计算放到下一轮巡检。</summary>
    /// <param name="entry">当前登记句柄。它的 QuartzDone 完成后必须释放返回的巡检记录。</param>
    /// <param name="scheduler">执行本次计划的调度器。</param>
    /// <param name="trigger">登记成功的触发器，保留本次登记的唯一键。</param>
    /// <returns>与本次登记绑定的移除凭据，计划成功、失败或取消时均需释放。</returns>
    internal IDisposable Track(ManagedTask entry, IScheduler scheduler, ITrigger trigger) {
        var watch = new Watch(this, entry, scheduler, trigger) { CheckAt = clock.GetUtcNow() };
        lock (_gate) _pending.Add(watch);
        return watch;
    }

    /// <summary>跨节拍共用四个并发名额。慢查询只占用自己的名额，其他名额可继续处理下个节拍到期的记录。</summary>
    /// <param name="stoppingToken">Host 停机时停止取项并传递取消信号给存储查询。</param>
    /// <returns>随 Host 运行的巡检循环。</returns>
    protected override Task ExecuteAsync(CancellationToken stoppingToken) {
        var options = new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = stoppingToken };
        return Parallel.ForEachAsync(TakeDueAsync(), options, InspectAsync);
    }

    /// <summary>由一个定时器连续提供到期记录。有空闲名额时才取出一项，不提前复制或积压整批计划。</summary>
    /// <param name="token">由并发循环传入，停机或工作线程出错时立即停止取项。</param>
    /// <returns>每个节拍按当时的截止时间取项，后续重排的记录留到下个节拍。</returns>
    private async IAsyncEnumerable<Watch> TakeDueAsync([EnumeratorCancellation] CancellationToken token = default) {
        using var timer = new PeriodicTimer(Tick, clock);
        while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false)) {
            var cutoff = clock.GetUtcNow();
            while (!token.IsCancellationRequested) {
                Watch watch;
                lock (_gate) {
                    if (_pending.Min is not { } first || first.CheckAt > cutoff) break;
                    watch = first;
                    _pending.Remove(watch);
                }
                yield return watch;
            }
        }
    }

    /// <summary>每次检查最多等待五秒。即使驱动同步阻塞或忽略取消，也能在有备用查询名额时继续巡检其他任务。</summary>
    /// <param name="watch">已从有序集合取出的独占记录，原查询结束前不会重新入队。</param>
    /// <param name="stoppingToken">Host 停机后停止领取名额，也不再等待未响应取消的查询。</param>
    /// <returns>本次检查已结束，或者已向仍在执行的查询发出取消请求。</returns>
    private async ValueTask InspectAsync(Watch watch, CancellationToken stoppingToken) {
        if (watch.Entry.QuartzDone.IsCompleted) return;
        await _queries.WaitAsync(stoppingToken).ConfigureAwait(false);
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var token = deadline.Token;
        deadline.CancelAfter(InspectionTimeout);
        // 不把取消令牌传给 Task.Run，确保即便排队期间超时，内部 finally 也能释放查询名额。
        var query = Task.Run(async () => {
            try {
                await InspectStorageAsync(watch, token, stoppingToken).ConfigureAwait(false);
            } finally {
                deadline.Dispose();
                _queries.Release();
            }
        });
        try {
            await query.WaitAsync(token).ConfigureAwait(false);
        } catch (OperationCanceledException) when (token.IsCancellationRequested) {
            if (!stoppingToken.IsCancellationRequested && !watch.Entry.QuartzDone.IsCompleted)
                TaskLog.InspectionFailed(logger, watch.Entry.Snapshot.Id, new TimeoutException("Quartz 巡检超过五秒，待原查询退出后重试。"));
            // 查询结束后仍需观察迟到的异常，不让超时任务产生未观察异常。
            _ = query.ContinueWith(task => { _ = task.Exception; }, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
    }

    /// <summary>实际访问 Quartz。每次读取后重新检查期限，禁止迟到的结果改写暂停状态或终止计划。</summary>
    /// <param name="watch">本次独占的巡检记录，只有真实查询退出后才可重新调度。</param>
    /// <param name="token">本轮的五秒期限，Host 停机时也会取消。</param>
    /// <param name="stoppingToken">区分整个服务停止和本轮超时，停止时不再排期。</param>
    /// <returns>已处理有效结果，并为仍活动的计划设置下一次巡检时间。</returns>
    private async Task InspectStorageAsync(Watch watch, CancellationToken token, CancellationToken stoppingToken) {
        var delay = Tick;
        try {
            if (watch.Entry.QuartzDone.IsCompleted) return;
            token.ThrowIfCancellationRequested();
            var scheduler = watch.Scheduler;
            var trigger = watch.Trigger;
            var status = scheduler.Status;
            token.ThrowIfCancellationRequested();
            if (status == SchedulerStatus.Shutdown) {
                watch.Entry.CompleteFromMonitor(new SchedulerException("Quartz 已关闭，计划无法继续触发。"));
            } else {
                var before = watch.Entry.Snapshot;
                var state = await scheduler.GetTriggerState(trigger.Key, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (state is TriggerState.None or TriggerState.Complete or TriggerState.Error) {
                    // 末次触发可能还在等待线程、监听器或业务返回。按本次触发器键同时检查预留和执行实例。
                    if (!await HasPendingFireAsync(scheduler, trigger.Key, token).ConfigureAwait(false)) {
                        token.ThrowIfCancellationRequested();
                        watch.Entry.CompleteFromMonitor(state == TriggerState.Error
                            ? new SchedulerException($"Quartz 触发器 {trigger.Key} 处于错误状态。") : null);
                    }
                } else {
                    var now = scheduler.TimeProvider.GetUtcNow();
                    // 触发被否决时没有业务回调更新排期。只有时间已过或外部改变暂停状态时才额外查存储。
                    var paused = state == TriggerState.Paused;
                    if (paused != (before.State == ScheduledTaskState.Paused)
                        || !paused && before.NextRunTime <= now) {
                        var stored = await scheduler.GetTrigger(trigger.Key, token).ConfigureAwait(false);
                        token.ThrowIfCancellationRequested();
                        if (stored is not null) watch.Entry.SyncQuartz(before, paused, stored.NextFireTimeUtc);
                    }
                    if (trigger.GetFireTimeAfter(now + LookAhead) is not null) delay = LookAhead;
                    else if (trigger.GetFireTimeAfter(now) is { } next && next - now > Tick) delay = next - now;
                }
            }
        } catch (OperationCanceledException) when (token.IsCancellationRequested) {
            delay = InspectionTimeout;
        } catch (Exception error) {
            TaskLog.InspectionFailed(logger, watch.Entry.Snapshot.Id, error);
            delay = TimeSpan.FromSeconds(5);
        }

        lock (_gate) {
            // 与 Dispose 共用锁，避免重新插入查询期间已经结束的旧记录。
            if (stoppingToken.IsCancellationRequested || watch.Entry.QuartzDone.IsCompleted) return;
            watch.CheckAt = clock.GetUtcNow() + delay;
            _pending.Add(watch);
        }
    }

    /// <summary>按完整触发器键检查是否还有执行实例。只按作业名查询会遗漏 Quartz 已预留但还没有关联作业的实例。</summary>
    /// <param name="scheduler">本次登记实际使用的调度器。</param>
    /// <param name="key">带唯一登记标识的触发器键。</param>
    /// <param name="token">本次检查的截止或停机令牌。</param>
    /// <returns>有已预留或正在执行的实例时返回 true。</returns>
    internal static async ValueTask<bool> HasPendingFireAsync(IScheduler scheduler, TriggerKey key, CancellationToken token) {
        var fires = await scheduler.QueryFireInstances(new FireInstanceQuery {
            TriggerGroup = GroupMatcher<TriggerKey>.GroupEquals(key.Group),
            TriggerName = NameMatcher<TriggerKey>.NameEquals(key.Name),
            State = null, Take = 1
        }, token).ConfigureAwait(false);
        return fires.Items.Count != 0;
    }
}
