using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quartz;
using Scaffold.DependencyInjection.Background;

namespace Scaffold.TaskManagementCenter;

/// <summary>每个 Host 维护一份活动任务表。仅管理通过本中心登记的任务，不接管其他模块直接创建的 Quartz 作业。</summary>
internal sealed class TaskManagementCenter(IBackgroundWorkQueue background, IScheduledTimeWork scheduled,
    ISchedulerFactory factory, TimeProvider clock, ILogger<TaskManagementCenter> logger,
    IServiceScopeFactory scopes, IServiceProviderIsService registrations)
    : ITaskManagementCenter, IHostedService {
    private const string QuartzGroup = "Scaffold.TaskManagementCenter";
    private readonly Dictionary<string, ManagedTask> _active = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private bool _stopping;

    public ITaskHandle? Find(string id) {
        lock (_gate) return _active.GetValueOrDefault(id);
    }

    public IReadOnlyList<TaskSnapshot> GetActive() {
        lock (_gate) return _active.Values.Select(task => task.Snapshot).ToArray();
    }

    public bool Cancel(string id) => Find(id)?.Cancel() ?? false;

    public Task<ITaskHandle> ScheduleAsync(string id, TaskSchedule schedule, Func<CancellationToken, Task> work,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(work);
        return RegisterAsync(id, schedule, (_, token) => work(token), cancellationToken);
    }

    public Task<ITaskHandle> ScheduleAsync<TJob>(string id, TaskSchedule schedule, CancellationToken cancellationToken = default)
        where TJob : class, IJob {
        if (schedule is not (TaskSchedule.Cron or TaskSchedule.Interval))
            throw new ArgumentException("IJob 需要 Quartz 的 Cron 或 Interval 计划。", nameof(schedule));
        if (!registrations.IsService(typeof(TJob)))
            throw new InvalidOperationException($"请在根容器中注册作业 {typeof(TJob).Name}。");

        return RegisterAsync(id, schedule, async (context, token) => {
            await using var scope = scopes.CreateAsyncScope();
            var job = scope.ServiceProvider.GetRequiredService<TJob>();
            await job.Execute(context!, token).ConfigureAwait(false);
        }, cancellationToken);
    }

    private async Task<ITaskHandle> RegisterAsync(string id, TaskSchedule schedule,
        Func<IJobExecutionContext?, CancellationToken, Task> work, CancellationToken cancellationToken) {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(schedule);
        cancellationToken.ThrowIfCancellationRequested();

        // 在调用任何执行器前预留 ID。立即触发的 Quartz 作业也能找到对应的业务委托。
        ManagedTask entry;
        lock (_gate) {
            if (_stopping) throw new InvalidOperationException("任务中心已停止接收任务。");
            if (_active.ContainsKey(id)) throw new InvalidOperationException($"任务“{id}”已登记。");
            entry = new ManagedTask(id, schedule, work, clock, cancellationToken);
            _active.Add(id, entry);
        }

        void Remove() { lock (_gate) _active.Remove(id); }
        try {
            // 后台和定点队列同步完成登记，返回的 Task 表示计划结束。不能在这里 await 每日计划。
            Task lifetime = schedule switch {
                TaskSchedule.Background rule => background.EnqueueAsync(entry.RunAsync, rule.Priority,
                    cancellationToken: entry.Token),
                TaskSchedule.Once rule => scheduled.ScheduleOnceAsync(rule.At, entry.RunAsync, entry.Token,
                    rule.Options ?? new OnceWorkOptions()),
                TaskSchedule.Daily rule => scheduled.ScheduleDailyAsync(rule.At, entry.RunAsync, entry.Token,
                    rule.Options ?? new DailyWorkOptions()),
                TaskSchedule.Cron or TaskSchedule.Interval => await RegisterQuartzAsync(entry).ConfigureAwait(false),
                _ => throw new ArgumentOutOfRangeException(nameof(schedule))
            };
            _ = ObserveAsync(entry, lifetime, Remove);
            return entry;
        } catch (Exception error) {
            // 队列已满、Cron 无效或 Quartz 拒绝登记时回滚占位，调用方可以修正后用原 ID 重试。
            await entry.FinishAsync(error is OperationCanceledException ? ScheduledTaskState.Cancelled : ScheduledTaskState.Failed,
                error is OperationCanceledException ? null : error, Remove, logger).ConfigureAwait(false);
            throw;
        }
    }

    private async Task ObserveAsync(ManagedTask entry, Task lifetime, Action remove) {
        var state = ScheduledTaskState.Succeeded;
        Exception? failure = null;
        try {
            await lifetime.ConfigureAwait(false);
            if (lifetime is Task<OnceWorkResult> once && await once.ConfigureAwait(false) == OnceWorkResult.SkippedLate)
                state = ScheduledTaskState.Skipped;
        } catch (OperationCanceledException) {
            state = ScheduledTaskState.Cancelled;
        } catch (Exception error) {
            state = ScheduledTaskState.Failed;
            failure = error;
            logger.LogError(error, "任务 {TaskId} 计划失败。", entry.Snapshot.Id);
        }
        await entry.FinishAsync(state, failure, remove, logger).ConfigureAwait(false);
    }

    private async Task<Task> RegisterQuartzAsync(ManagedTask entry) {
        var plan = entry.Snapshot;
        var key = new JobKey(plan.Id, QuartzGroup);
        var job = JobBuilder.Create<DispatchJob>().WithIdentity(key).Build();
        var trigger = TriggerBuilder.Create().WithIdentity(entry.RegistrationId, QuartzGroup).ForJob(key);
        switch (plan.Schedule) {
            case TaskSchedule.Cron cron:
                ArgumentException.ThrowIfNullOrWhiteSpace(cron.Expression);
                trigger.WithCronSchedule(cron.Expression, builder => builder.InTimeZone(cron.TimeZone ?? clock.LocalTimeZone)
                    .WithMisfireInstruction(CronTriggerMisfireInstruction.DoNothing));
                break;
            case TaskSchedule.Interval interval:
                if (interval.Every < TimeSpan.FromMilliseconds(1) || interval.Count is <= 0)
                    throw new ArgumentOutOfRangeException(nameof(interval), "间隔至少为一毫秒，总次数必须为正数。");
                if (interval.StartAt is { } start) trigger.StartAt(start);
                trigger.WithSimpleSchedule(builder => {
                    builder.WithInterval(interval.Every);
                    // Quartz 的 RepeatCount 不包括第一次执行，对外只暴露总次数。
                    if (interval.Count is { } count) builder.WithRepeatCount(count - 1);
                    else builder.RepeatForever();
                });
                break;
        }

        var scheduler = await factory.GetScheduler(entry.Token).ConfigureAwait(false);
        await scheduler.ScheduleJob(job, trigger.Build(), cancellationToken: entry.Token).ConfigureAwait(false);
        return WaitAndRemoveAsync();

        async Task WaitAndRemoveAsync() {
            try { await entry.QuartzDone.ConfigureAwait(false); }
            finally {
                // 不使用已经取消的业务令牌。只删除本中心登记成功的作业，不关闭 Host 的共享调度器。
                await scheduler.DeleteJob(key).ConfigureAwait(false);
            }
        }
    }

    // 构造函数由根容器工厂显式注册。Quartz 只保存作业标识，不序列化模块委托。
    [DisallowConcurrentExecution]
    internal sealed class DispatchJob(TaskManagementCenter center) : IJob {
        public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) {
            var key = context.JobDetail.Key;
            if (key.Group != QuartzGroup || center.Find(key.Name) is not ManagedTask entry
                || entry.RegistrationId != context.Trigger.Key.Name) return ValueTask.CompletedTask;
            return entry.RunQuartzAsync(context, cancellationToken, center.Logger);
        }
    }

    private ILogger Logger => logger;

    Task IHostedService.StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    async Task IHostedService.StopAsync(CancellationToken cancellationToken) {
        ManagedTask[] tasks;
        lock (_gate) {
            _stopping = true;
            tasks = _active.Values.ToArray();
        }
        // 先全部通知，再等待退出，避免第一个慢任务阻止其他任务接收取消信号。
        foreach (var task in tasks) task.Cancel();
        await Task.WhenAll(tasks.Select(task => task.Completion)).WaitAsync(cancellationToken).ConfigureAwait(false);
    }
}
