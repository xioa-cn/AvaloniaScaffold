using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Quartz;
using Quartz.Impl;
using Scaffold.DependencyInjection.Background;
using Scaffold.TaskManagementCenter;

namespace ScaffoldCommon.Test;

public sealed partial class TaskManagementCenterTest {
    [Fact]
    public async Task ModuleShutdownWaitsForOriginalHandlesOnlyAndKeepsBusinessFailures() {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var error = new IOException("设备关闭失败");
        var later = new TaskSchedule.Once(DateTimeOffset.UtcNow.AddHours(1));
        Task<ITaskHandle> Add(string id) => _center.ScheduleAsync(id, later, _ => Task.CompletedTask);
        var others = await Task.WhenAll(Add("Line010.Read"), Add("line01.Read"), Add("Line01"));
        var queued = await Add("Line01.Sensor.Read");
        var running = await _center.ScheduleAsync("Line01.Poll", new TaskSchedule.Interval(TimeSpan.FromSeconds(10)),
            async token => {
                entered.TrySetResult();
                try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
                catch (OperationCanceledException) when (token.IsCancellationRequested) {
                    await release.Task.WaitAsync(Limit);
                    throw error;
                }
            });
        try {
            await entered.Task.WaitAsync(Limit);
            var stop = _center.CancelModuleAsync("Line01");
            Assert.Equal(ScheduledTaskState.Cancelled, (await queued.Completion.WaitAsync(Limit)).State);
            Assert.False(stop.IsCompleted);
            var replacement = await Add("Line01.Sensor.Read");
            release.TrySetResult();
            var results = await stop.WaitAsync(Limit);
            Assert.Equal(2, results.Count);
            Assert.Contains(queued.Snapshot, results);
            Assert.Contains(running.Snapshot, results);
            Assert.Equal(ScheduledTaskState.Failed, running.Snapshot.State);
            Assert.Same(error, running.Snapshot.LastError);
            Assert.Same(replacement, _center.Find("Line01.Sensor.Read"));
            Assert.All(others, other => Assert.Equal(ScheduledTaskState.Waiting, other.Snapshot.State));
            Assert.Empty(await _center.CancelModuleAsync("Line02"));
        } finally { release.TrySetResult(); }
    }

    [Fact]
    public async Task ModuleStopValidatesWholeBatchBeforeCancellingAndAllowsAbandoningTheWait() {
        var pending = await _center.ScheduleAsync("A.Pending", new TaskSchedule.Once(DateTimeOffset.UtcNow.AddHours(1)),
            _ => Task.CompletedTask);
        await Assert.ThrowsAsync<ArgumentException>(() => _center.CancelModuleAsync("A.Pending"));
        await Assert.ThrowsAsync<ArgumentException>(() => _center.CancelModuleAsync(" "));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _center.CancelModuleAsync("A", new CancellationToken(true)));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var parent = await _center.ScheduleAsync("A.Parent", new TaskSchedule.Background(), async token => {
            await Assert.ThrowsAsync<InvalidOperationException>(() => _center.CancelModuleAsync("A"));
            entered.TrySetResult();
            await release.Task.WaitAsync(Limit);
            token.ThrowIfCancellationRequested();
        });
        try {
            await entered.Task.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Waiting, pending.Snapshot.State);
            using var stopWaiting = new CancellationTokenSource();
            var stop = _center.CancelModuleAsync("A", stopWaiting.Token);
            stopWaiting.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stop);
            Assert.Equal(ScheduledTaskState.Cancelling, parent.Snapshot.State);
            Assert.Equal(ScheduledTaskState.Cancelled, (await pending.Completion.WaitAsync(Limit)).State);
            var retry = _center.CancelModuleAsync("A");
            Assert.False(retry.IsCompleted);
            release.TrySetResult();
            Assert.Equal(ScheduledTaskState.Cancelled, Assert.Single(await retry.WaitAsync(Limit)).State);
        } finally { release.TrySetResult(); }
    }

    [Fact]
    public async Task WaitingForOwnCompletionFailsOnEveryExecutor() {
        await Check(new TaskSchedule.Background());
        await Check(new TaskSchedule.Once(DateTimeOffset.UtcNow));
        await Check(new TaskSchedule.Interval(TimeSpan.FromSeconds(1), Count: 1));
        await Check(new TaskSchedule.Cron("0/1 * * * * ?", StopOnFailure: true));
        await Check(new TaskSchedule.Daily(TimeOnly.FromDateTime(DateTime.UtcNow.AddMilliseconds(500)),
            new DailyWorkOptions { TimeZone = TimeZoneInfo.Utc, StopOnFailure = true }));

        async Task Check(TaskSchedule rule) {
            var plan = await _center.ScheduleAsync("self", rule, async token => {
                await Task.Yield();
                // 即使保护逻辑失效也要让测试退出，避免永久占用工作线程。
                await _center.Find("self")!.Completion.WaitAsync(TimeSpan.FromMilliseconds(300), token);
            });
            var result = await plan.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Failed, result.State);
            Assert.IsType<InvalidOperationException>(result.LastError);
            Assert.Null(_center.Find("self"));
        }
    }

    [Fact]
    public async Task OnceTimeoutCountsAsOneFailedRoundAndNotifiesWithTheSameError() {
        var notified = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var options = new OnceWorkOptions {
            RunTimeout = TimeSpan.FromMilliseconds(80),
            OnFailure = failure => notified.TrySetResult(failure.Error)
        };
        var plan = await _center.ScheduleAsync("timeout.once", new TaskSchedule.Once(DateTimeOffset.UtcNow, options),
            token => Task.Delay(Timeout.InfiniteTimeSpan, token));
        var result = await plan.Completion.WaitAsync(Limit);
        Assert.Equal(ScheduledTaskState.Failed, result.State);
        Assert.IsType<TimeoutException>(result.LastError);
        Assert.Same(result.LastError, await notified.Task.WaitAsync(Limit));
        Assert.Equal(1, result.FailureCount);
        Assert.Equal(1, result.ConsecutiveFailures);
    }

    [Fact]
    public async Task NestedBackgroundWaitFailsFastAndQueuedChildCanStillRun() {
        ITaskHandle? child = null;
        var parent = await _center.ScheduleAsync("Parent", new TaskSchedule.Background(), async token => {
            await Task.Yield();
            child = await _center.ScheduleAsync("Child", new TaskSchedule.Background(), _ => Task.CompletedTask);
            await child.Completion.WaitAsync(token);
        });
        var result = await parent.Completion.WaitAsync(Limit);
        Assert.Equal(ScheduledTaskState.Failed, result.State);
        Assert.IsType<InvalidOperationException>(result.LastError);
        Assert.Equal(ScheduledTaskState.Succeeded, (await child!.Completion.WaitAsync(Limit)).State);
        var followup = await _center.ScheduleAsync("Next", new TaskSchedule.Background(), _ => Task.CompletedTask);
        Assert.Equal(ScheduledTaskState.Succeeded, (await followup.Completion.WaitAsync(Limit)).State);
    }

    private sealed class Veto : ITriggerListener {
        public ValueTask<bool> VetoJobExecution(ITrigger trigger, IJobExecutionContext context,
            CancellationToken cancellationToken = default) => ValueTask.FromResult(true);
    }

    [Fact]
    public async Task VetoedFinalIntervalAndCronReleaseTheirIds() {
        var scheduler = await _host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
        scheduler.ListenerManager.AddTriggerListener(new Veto());
        var at = DateTimeOffset.UtcNow.AddSeconds(2);
        var cron = new TaskSchedule.Cron($"{at.Second} {at.Minute} {at.Hour} {at.Day} {at.Month} ? {at.Year}", TimeZoneInfo.Utc);
        var plans = new[] {
            await _center.ScheduleAsync("veto.cron", cron, _ => throw new InvalidOperationException()),
            await _center.ScheduleAsync("veto.interval", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1),
                _ => throw new InvalidOperationException())
        };
        foreach (var plan in plans) {
            var final = await plan.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Skipped, final.State);
            Assert.Equal(0, final.RunCount);
            Assert.Null(_center.Find(final.Id));
            var next = await _center.ScheduleAsync(final.Id, new TaskSchedule.Background(), _ => Task.CompletedTask);
            Assert.Equal(ScheduledTaskState.Succeeded, (await next.Completion.WaitAsync(Limit)).State);
        }
    }

    private sealed class HoldDispatch : ITriggerListener {
        internal readonly TaskCompletionSource Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async ValueTask<bool> VetoJobExecution(ITrigger trigger, IJobExecutionContext context,
            CancellationToken cancellationToken = default) {
            Entered.TrySetResult();
            await Release.Task.WaitAsync(Limit, cancellationToken);
            return false;
        }
    }

    [Fact]
    public async Task PendingDispatchCannotBeMistakenForAMissedFire() {
        var gate = new HoldDispatch();
        var scheduler = await _host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
        scheduler.ListenerManager.AddTriggerListener(gate);
        var plan = await _center.ScheduleAsync("held", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1),
            _ => Task.CompletedTask);
        try {
            await gate.Entered.Task.WaitAsync(Limit);
            await Task.Delay(1400);
            Assert.False(plan.Completion.IsCompleted);
            Assert.Equal(0, plan.Snapshot.RunCount);
        } finally { gate.Release.TrySetResult(); }
        Assert.Equal(ScheduledTaskState.Succeeded, (await plan.Completion.WaitAsync(Limit)).State);
    }

    [Fact]
    public async Task CancellationCannotHideCleanupExceptions() {
        await Check(new TaskSchedule.Background());
        await Check(new TaskSchedule.Once(DateTimeOffset.UtcNow));
        await Check(new TaskSchedule.Interval(TimeSpan.FromSeconds(1)));
        await Check(new TaskSchedule.Cron("0/1 * * * * ?"));
        await Check(new TaskSchedule.Daily(TimeOnly.FromDateTime(DateTime.UtcNow.AddMilliseconds(600)),
            new DailyWorkOptions { TimeZone = TimeZoneInfo.Utc }));

        async Task Check(TaskSchedule schedule) {
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var failure = new InvalidOperationException("设备关闭失败");
            var plan = await _center.ScheduleAsync("cleanup", schedule, async token => {
                entered.TrySetResult();
                try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
                finally { throw failure; }
            });
            await entered.Task.WaitAsync(Limit);
            plan.Cancel();
            var result = await plan.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Failed, result.State);
            Assert.Equal(1, result.FailureCount);
            Assert.Equal(1, result.ConsecutiveFailures);
            Assert.NotNull(result.LastDuration);
            Assert.Same(failure, result.LastError);
        }
    }

    private sealed class InstructionJob : IJob {
        public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) {
            if (context.RefireCount != 0) return ValueTask.CompletedTask;
            throw context.JobDetail.Key.Name switch {
                "refire" => new JobExecutionException("retry") { RefireImmediately = true },
                "stop-one" => new JobExecutionException("stop") { UnscheduleFiringTrigger = true },
                _ => new JobExecutionException("stop") { UnscheduleAllTriggers = true }
            };
        }
    }

    private sealed class ObserveJob : IJobListener {
        internal readonly TaskCompletionSource<JobExecutionException?> Seen = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal int Refires;
        public ValueTask JobWasExecuted(IJobExecutionContext context, JobExecutionException? jobException,
            CancellationToken cancellationToken = default) {
            Refires = context.RefireCount;
            Seen.TrySetResult(jobException);
            return ValueTask.CompletedTask;
        }
    }

    [Theory]
    [InlineData("stop-one")]
    [InlineData("stop-all")]
    [InlineData("refire")]
    public async Task QuartzInstructionsReachListenersAndMatchHandleLifetime(string id) {
        var observer = new ObserveJob();
        var scheduler = await _host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
        scheduler.ListenerManager.AddJobListener(observer);
        var retry = id == "refire";
        var plan = await _center.ScheduleAsync<InstructionJob>(id,
            new TaskSchedule.Interval(TimeSpan.FromMilliseconds(100), retry ? 1 : 2));
        var result = await plan.Completion.WaitAsync(Limit);
        var observed = await observer.Seen.Task.WaitAsync(Limit);
        // Quartz 在同一触发上下文内完成立即重试，监听器拿到的是重试后的最终结果。
        if (retry) {
            Assert.Null(observed);
            Assert.Equal(1, observer.Refires);
        } else Assert.Same(result.LastError, observed);
        Assert.IsType<JobExecutionException>(result.LastError);
        Assert.Equal(retry ? ScheduledTaskState.Succeeded : ScheduledTaskState.Failed, result.State);
        Assert.Equal(retry ? 2 : 1, result.RunCount);
        Assert.Equal(1, result.FailureCount);
        Assert.Equal(retry ? 0 : 1, result.ConsecutiveFailures);
        Assert.Null(result.CleanupError);
        Assert.Null(_center.Find(id));
    }

    [Fact]
    public async Task IntervalRejectsOverflowWithoutReservingId() {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _center.ScheduleAsync("too-long",
            new TaskSchedule.Interval(TimeSpan.MaxValue, 2), _ => Task.CompletedTask));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _center.ScheduleAsync("too-long",
            new TaskSchedule.Interval(TimeSpan.MaxValue), _ => Task.CompletedTask));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _center.ScheduleAsync("too-long",
            new TaskSchedule.Interval(TimeSpan.FromDays(1), int.MaxValue), _ => Task.CompletedTask));
        var valid = await _center.ScheduleAsync("too-long", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1),
            _ => Task.CompletedTask);
        Assert.Equal(ScheduledTaskState.Succeeded, (await valid.Completion.WaitAsync(Limit)).State);
    }

    [Fact]
    public async Task FinishedSnapshotsDropCallbacksWithoutChangingCallerOptions() {
        var options = new OnceWorkOptions(TimeSpan.FromMinutes(1)) {
            OnFailure = _ => { }, OnFailureAsync = (_, _) => ValueTask.CompletedTask,
            OnSkipped = _ => { }, OnSkippedAsync = (_, _) => ValueTask.CompletedTask
        };
        var plan = await _center.ScheduleAsync("callbacks", new TaskSchedule.Once(DateTimeOffset.UtcNow, options),
            _ => Task.CompletedTask);
        var once = Assert.IsType<TaskSchedule.Once>((await plan.Completion.WaitAsync(Limit)).Schedule);
        Assert.Equal(new OnceWorkOptions(options.MaxLateness), once.Options);
        Assert.NotNull(options.OnFailure);
        var daily = await _center.ScheduleAsync("callbacks", new TaskSchedule.Daily(new TimeOnly(9, 0),
            new DailyWorkOptions { OnFailure = _ => { }, OnSkippedAsync = (_, _) => ValueTask.CompletedTask,
                StopOnFailure = true }), _ => Task.CompletedTask);
        daily.Cancel();
        var rule = Assert.IsType<TaskSchedule.Daily>((await daily.Completion.WaitAsync(Limit)).Schedule);
        Assert.Equal(new DailyWorkOptions { StopOnFailure = true }, rule.Options);
    }

    private sealed class TestScheduler(IScheduler scheduler, int failures) : DelegatingScheduler(scheduler) {
        /// <summary>模拟存储已恢复触发器，但应答还在传输中的情况。</summary>
        internal Func<Task>? AfterResume;
        /// <inheritdoc/>
        public override async ValueTask<bool> ResumeTrigger(TriggerKey triggerKey, CancellationToken cancellationToken = default) {
            var result = await base.ResumeTrigger(triggerKey, cancellationToken);
            if (AfterResume is { } callback) await callback();
            return result;
        }
        internal int Attempts;
        internal Func<Task>? AfterStore;
        public override async ValueTask<DateTimeOffset> ScheduleJob(IJobDetail jobDetail, ITrigger trigger,
            ScheduleJobOptions options = default, CancellationToken cancellationToken = default) {
            var first = await base.ScheduleJob(jobDetail, trigger, options, cancellationToken);
            if (AfterStore is { } callback) await callback();
            return first;
        }
        internal Func<CancellationToken, Task>? BeforeCleanup;
        /// <summary>读取归属后、真正清理前切换同名作业，用于复现共享调度器中的替换竞争。</summary>
        internal Func<Task>? AfterLookup;
        public override async ValueTask<IJobDetail?> GetJobDetail(JobKey jobKey, CancellationToken cancellationToken = default) {
            if (BeforeCleanup is { } wait) await wait(cancellationToken);
            var result = await base.GetJobDetail(jobKey, cancellationToken);
            if (AfterLookup is { } replace) await replace();
            return result;
        }

        internal Func<TriggerKey, CancellationToken, ValueTask<TriggerState>>? Inspect;
        public override ValueTask<TriggerState> GetTriggerState(TriggerKey triggerKey, CancellationToken cancellationToken = default) =>
            Inspect?.Invoke(triggerKey, cancellationToken) ?? base.GetTriggerState(triggerKey, cancellationToken);

        public override ValueTask<bool> UnscheduleJob(TriggerKey triggerKey, CancellationToken cancellationToken = default) {
            if (Interlocked.Increment(ref Attempts) <= failures) throw new IOException("Quartz storage unavailable");
            return base.UnscheduleJob(triggerKey, cancellationToken);
        }
    }

    private sealed class TestSchedulerFactory(ISchedulerFactory inner, int failures) : ISchedulerFactory {
        internal TestScheduler? Wrapped;
        public async ValueTask<IScheduler> GetScheduler(CancellationToken cancellationToken = default) =>
            Wrapped ??= new TestScheduler(await inner.GetScheduler(cancellationToken), failures);
        public ValueTask<List<IScheduler>> GetAllSchedulers(CancellationToken cancellationToken = default) =>
            inner.GetAllSchedulers(cancellationToken);
        public ValueTask<IScheduler?> LookupScheduler(string schedName, CancellationToken cancellationToken = default) =>
            inner.LookupScheduler(schedName, cancellationToken);
    }

    private static IHost BuildTestHost(int failures) {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddQuartz(q => q.ConfigureScheduler(o => o.InstanceName = "cleanup-test"));
        var original = builder.Services.Last(x => !x.IsKeyedService && x.ServiceType == typeof(ISchedulerFactory));
        builder.Services.AddSingleton<ISchedulerFactory>(sp =>
            new TestSchedulerFactory((ISchedulerFactory)original.ImplementationFactory!(sp), failures));
        builder.Services.AddTaskManagementCenter();
        return builder.Build();
    }

    /// <summary>恢复应答返回前先发生触发，不能按旧的暂停缓存误跳过这一轮。</summary>
    [Fact]
    public async Task ResumeAcknowledgementCanArriveAfterTheFirstDeviceRun() {
        var host = BuildTestHost(0);
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var scheduler = Assert.IsType<TestScheduler>(await host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler());
            var plan = await center.ScheduleAsync("resume", new TaskSchedule.Interval(TimeSpan.FromHours(1), 2,
                DateTimeOffset.UtcNow.AddMilliseconds(600)) { MutexKey = "PLC" }, _ => Task.CompletedTask);
            Assert.True(await plan.PauseAsync());
            scheduler.AfterResume = () => AwaitSnapshotAsync(plan, s => s.RunCount + s.SkippedCount > 0);
            Assert.True(await plan.ResumeAsync());
            Assert.Equal(1, plan.Snapshot.RunCount);
            Assert.Equal(0, plan.Snapshot.SkippedCount);
        } finally { await host.StopAsync(Limit); }
    }

    /// <summary>存储忽略取消时句柄仍能结束。旧查询迟到返回后，不得清除已经复用 ID 的新登记。</summary>
    [Fact]
    public async Task CleanupDeadlineDetachesAnUncooperativeStoreAndProtectsReuse() {
        var host = BuildTestHost(0);
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var returned = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var scheduler = Assert.IsType<TestScheduler>(await host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler());
            scheduler.BeforeCleanup = async _ => {
                scheduler.BeforeCleanup = null;
                await release.Task;
                returned.SetResult();
            };
            var rule = new TaskSchedule.Interval(TimeSpan.FromHours(1), StartAt: DateTimeOffset.UtcNow.AddHours(1));
            var old = await center.ScheduleAsync("slow", rule, _ => Task.CompletedTask);
            old.Cancel();
            var result = await old.Completion.WaitAsync(Limit);
            Assert.IsType<TimeoutException>(result.CleanupError);
            Assert.Equal(ScheduledTaskState.Failed, result.State);
            Assert.Null(center.Find("slow"));
            var current = await center.ScheduleAsync("slow", rule, _ => Task.CompletedTask);
            release.SetResult();
            await returned.Task.WaitAsync(Limit);
            Assert.True(await current.PauseAsync());
            Assert.True(current.Cancel());
            Assert.Null((await current.Completion.WaitAsync(Limit)).CleanupError);
        } finally {
            release.TrySetResult();
            await host.StopAsync(Limit);
        }
    }

    /// <summary>在旧作业归属检查与删除之间替换同名作业。中心只能回收旧登记的触发器。</summary>
    [Fact]
    public async Task CleanupPreservesForeignReplacementAfterOwnershipCheck() {
        var host = BuildTestHost(0);
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var scheduler = Assert.IsType<TestScheduler>(await host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler());
            var key = new JobKey("replacement", "Scaffold.TaskManagementCenter");
            var later = DateTimeOffset.UtcNow.AddDays(1);
            var original = await center.ScheduleAsync(key.Name, new TaskSchedule.Interval(TimeSpan.FromHours(1),
                StartAt: later), _ => Task.CompletedTask);
            var replacement = JobBuilder.Create<InstructionJob>().WithIdentity(key).Build();
            var trigger = TriggerBuilder.Create().ForJob(key).StartAt(later).Build();
            scheduler.AfterLookup = async () => {
                scheduler.AfterLookup = null;
                Assert.True(await scheduler.DeleteJob(key));
                await scheduler.ScheduleJob(replacement, trigger);
            };
            Assert.True(original.Cancel());
            var result = await original.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Cancelled, result.State);
            Assert.Null(result.CleanupError);
            Assert.NotNull(await scheduler.GetTrigger(trigger.Key));
            Assert.Equal(typeof(InstructionJob), (await scheduler.GetJobDetail(key))!.JobType);
        } finally { await host.StopAsync(Limit); }
    }

    [Fact]
    public async Task CancellationDuringQuartzCleanupCannotRewriteSuccess() {
        var host = BuildTestHost(0);
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var scheduler = Assert.IsType<TestScheduler>(await host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler());
            var cleaning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            scheduler.BeforeCleanup = token => {
                cleaning.TrySetResult();
                return release.Task.WaitAsync(token);
            };
            var plan = await center.ScheduleAsync("finished", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1),
                _ => Task.CompletedTask);
            await cleaning.Task.WaitAsync(Limit);
            Assert.Same(plan, center.Find("finished"));
            Assert.False(plan.Completion.IsCompleted);
            Assert.False(plan.Cancel());
            release.TrySetResult();
            Assert.Equal(ScheduledTaskState.Succeeded, (await plan.Completion.WaitAsync(Limit)).State);
            Assert.Null(center.Find("finished"));
        } finally {
            release.TrySetResult();
            await host.StopAsync(Limit);
        }
    }

    /// <summary>四个存储查询忽略取消时，后续巡检仍可处理第五条记录。过期的错误结果不能再终止原来的计划。</summary>
    [Fact]
    public async Task ExpiredQuartzQueriesDoNotBlockFollowingChecksOrApplyStaleErrors() {
        var host = BuildTestHost(0);
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var scheduler = Assert.IsType<TestScheduler>(await host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler());
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var returned = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var expired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var count = 0;
            var cancelled = 0;
            var exited = 0;
            scheduler.Inspect = async (_, token) => {
                int index = Interlocked.Increment(ref count);
                if (index <= 4) {
                    using var registration = token.Register(() => {
                        if (Interlocked.Increment(ref cancelled) == 4) expired.TrySetResult();
                    });
                    if (index == 4) started.SetResult();
                    await release.Task;
                    if (Interlocked.Increment(ref exited) == 4) returned.SetResult();
                }
                return TriggerState.Error;
            };
            var rule = new TaskSchedule.Interval(TimeSpan.FromHours(1), StartAt: DateTimeOffset.UtcNow.AddHours(1));
            var blocked = new List<ITaskHandle>();
            for (var i = 0; i < 4; i++)
                blocked.Add(await center.ScheduleAsync($"probe.{i}", rule, _ => Task.CompletedTask));
            await started.Task.WaitAsync(Limit);
            var last = await center.ScheduleAsync("probe.last", rule, _ => Task.CompletedTask);
            Assert.Equal(ScheduledTaskState.Failed, (await last.Completion.WaitAsync(Limit)).State);
            await expired.Task.WaitAsync(Limit);
            Assert.Equal(5, Volatile.Read(ref count));
            scheduler.Inspect = null;
            release.SetResult();
            await returned.Task.WaitAsync(Limit);
            foreach (var handle in blocked) {
                Assert.True(await handle.PauseAsync());
                Assert.True(handle.Cancel());
                Assert.Equal(ScheduledTaskState.Cancelled, (await handle.Completion.WaitAsync(Limit)).State);
            }
        } finally {
            release.TrySetResult();
            await host.StopAsync(Limit);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SlowInspectionDoesNotBlockAnotherTriggerInError(bool registerDuringInspection) {
        var host = BuildTestHost(0);
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var scheduler = Assert.IsType<TestScheduler>(await host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler());
            var slow = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var first = 0;
            scheduler.Inspect = async (_, token) => {
                if (Interlocked.Increment(ref first) == 1) {
                    slow.TrySetResult();
                    await release.Task.WaitAsync(token);
                    return TriggerState.Normal;
                }
                return TriggerState.Error;
            };
            var rule = new TaskSchedule.Interval(TimeSpan.FromHours(1), StartAt: DateTimeOffset.UtcNow.AddHours(1));
            var a = await center.ScheduleAsync("probe.a", rule, _ => Task.CompletedTask);
            if (registerDuringInspection) await slow.Task.WaitAsync(Limit);
            var b = await center.ScheduleAsync("probe.b", rule, _ => Task.CompletedTask);
            await slow.Task.WaitAsync(Limit);
            var completed = await Task.WhenAny(a.Completion, b.Completion).WaitAsync(TimeSpan.FromSeconds(3));
            var failed = await completed;
            Assert.Equal(ScheduledTaskState.Failed, failed.State);
            Assert.IsType<SchedulerException>(failed.LastError);
            Assert.Equal(0, failed.RunCount);
            Assert.Single(center.GetActive());
        } finally {
            release.TrySetResult();
            await host.StopAsync(Limit);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task QuartzCleanupRetriesRetainOriginalFailureAndAllowIdReuse(int failures) {
        var host = BuildTestHost(failures);
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var error = new InvalidOperationException("business");
            var handle = await center.ScheduleAsync("clean", new TaskSchedule.Interval(TimeSpan.FromSeconds(30),
                StopOnFailure: true), _ => throw error);
            var failed = await handle.Completion.WaitAsync(Limit);
            Assert.Same(error, failed.LastError);
            Assert.Equal(1, failed.FailureCount);
            if (failures == 3) Assert.IsType<IOException>(failed.CleanupError);
            else Assert.Null(failed.CleanupError);
            var factory = Assert.IsType<TestSchedulerFactory>(host.Services.GetRequiredService<ISchedulerFactory>());
            Assert.Equal(Math.Min(failures + 1, 3), factory.Wrapped!.Attempts);
            var next = await center.ScheduleAsync("clean", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1),
                _ => Task.CompletedTask);
            Assert.Equal(ScheduledTaskState.Succeeded, (await next.Completion.WaitAsync(Limit)).State);
        } finally { await host.StopAsync(Limit); }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{}")]
    [InlineData("""{"TaskManagement":{"MaxActiveTasks":null,"MaxActiveTasksPerModule":null,"WarningThreshold":null,"HistoryCapacity":0}}""")]
    public void OptionalConfigurationKeepsDefaults(string? json) {
        var services = new ServiceCollection();
        services.AddTaskManagementCenter();
        if (json is not null)
            services.AddSingleton<IConfiguration>(_ => new ConfigurationBuilder().AddJsonStream(
                new MemoryStream(Encoding.UTF8.GetBytes(json))).Build());
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<TaskManagementOptions>>().Value;
        Assert.Null(options.MaxActiveTasks);
        Assert.Null(options.MaxActiveTasksPerModule);
        Assert.Null(options.MaxQuartzMutexWaiters);
        Assert.Null(options.WarningThreshold);
        Assert.Equal(0, options.HistoryCapacity);
    }

    [Fact]
    public void CodeCanOverrideOneSettingWithoutLosingOtherSettings() {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration["TaskManagement:MaxActiveTasks"] = "10";
        builder.Configuration["TaskManagement:HistoryCapacity"] = "5";
        builder.Services.AddTaskManagementCenter();
        builder.Services.Configure<TaskManagementOptions>(o => o.HistoryCapacity = 3);
        builder.Services.AddTaskManagementCenter();
        using var host = builder.Build();
        var options = host.Services.GetRequiredService<IOptions<TaskManagementOptions>>().Value;
        Assert.Equal(10, options.MaxActiveTasks);
        Assert.Equal(3, options.HistoryCapacity);
    }

    [Theory]
    [InlineData("MaxActiveTasks", "0")]
    [InlineData("CancellationWarningAfter", "00:00:00")]
    [InlineData("MaxActiveTasksPerModule", "-1")]
    [InlineData("MaxQuartzMutexWaiters", "-1")]
    [InlineData("WarningThreshold", "0")]
    [InlineData("WarningThreshold", "11")]
    [InlineData("HistoryCapacity", "-1")]
    [InlineData("RunHistoryCapacity", "-1")]
    [InlineData("DeviceFailureThreshold", "0")]
    [InlineData("DeviceCooldown", "00:00:00")]
    public async Task InvalidSettingsIdentifyTheKeyAtStartup(string key, string value) {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration["TaskManagement:MaxActiveTasks"] = "10";
        builder.Configuration[$"TaskManagement:{key}"] = value;
        builder.Services.AddTaskManagementCenter();
        using var host = builder.Build();
        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());
        Assert.Contains($"TaskManagement:{key}", error.Message);
    }

    /// <summary>同一业务 ID 跨执行器复用时，每份登记独占统计和历史，拒绝登记不挤掉已有结果。</summary>
    [Fact]
    public async Task ReusedIdKeepsSeparateHistoryAndMetricsAcrossExecutors() {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddQuartz(q => q.ConfigureScheduler(o => o.InstanceName = "executor-history"));
        builder.Services.Configure<TaskManagementOptions>(options => {
            options.MaxActiveTasksPerModule = 1;
            options.HistoryCapacity = 3;
        });
        builder.Services.AddTaskManagementCenter();
        var host = builder.Build();
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            const string id = "Station01.Read";
            var background = await center.ScheduleAsync(id, new TaskSchedule.Background(),
                _ => Task.FromException(new IOException("设备离线")));
            var failed = await background.Completion.WaitAsync(Limit);
            Assert.Equal(1, failed.FailureCount);
            Assert.NotNull(failed.LastFailedAt);

            var once = await center.ScheduleAsync(id, new TaskSchedule.Once(DateTimeOffset.UtcNow.AddMinutes(-1),
                new OnceWorkOptions(TimeSpan.Zero)), _ => Task.CompletedTask);
            var skipped = await once.Completion.WaitAsync(Limit);
            Assert.Equal(1, skipped.SkippedCount);
            Assert.Null(skipped.LastFailedAt);
            Assert.Null(skipped.AverageDuration);

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => center.ScheduleAsync(id,
                new TaskSchedule.Interval(TimeSpan.Zero), _ => Task.CompletedTask));
            Assert.Equal([skipped, failed], center.GetHistory());
            var quartz = await center.ScheduleAsync(id, new TaskSchedule.Interval(TimeSpan.FromSeconds(1), Count: 1),
                _ => Task.CompletedTask);
            var succeeded = await quartz.Completion.WaitAsync(Limit);
            Assert.NotNull(succeeded.LastSucceededAt);
            Assert.Equal(0, succeeded.FailureCount);
            Assert.Equal(0, succeeded.SkippedCount);
            Assert.Equal([succeeded, skipped, failed], center.GetHistory());
            Assert.Equal(3, center.GetHistory().Select(item => item.RegistrationId).Distinct().Count());
            Assert.Null(center.Find(id));
        } finally { await host.StopAsync(Limit); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CapacityRollsBackOnRejectionAndHistoryEvictsOldest(bool useJson) {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        using var logs = new TestLogFactory();
        builder.Services.AddQuartz(q => q.ConfigureScheduler(o => o.InstanceName = "limits-test"));
        if (useJson) {
            using var json = new MemoryStream("""
                {
                  "TaskManagement": {
                    "MaxActiveTasks": 2,
                    "MaxActiveTasksPerModule": 1,
                    "WarningThreshold": 2,
                    "HistoryCapacity": 2
                  }
                }
                """u8.ToArray());
            builder.Configuration.AddJsonStream(json);
        } else {
            builder.Services.Configure<TaskManagementOptions>(o => {
                o.MaxActiveTasks = 2;
                o.MaxActiveTasksPerModule = 1;
                o.WarningThreshold = 2;
                o.HistoryCapacity = 2;
            });
        }
        builder.Services.AddTaskManagementCenter(logs);
        var host = builder.Build();
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            Task<ITaskHandle> Add(string id) => center.ScheduleAsync(id,
                new TaskSchedule.Once(DateTimeOffset.UtcNow.AddDays(1)), _ => Task.CompletedTask);
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => center.ScheduleAsync("A.bad",
                new TaskSchedule.Interval(TimeSpan.Zero), _ => Task.CompletedTask));
            Assert.Empty(center.GetHistory());
            var a = await Add("A.first");
            Assert.Equal("A", a.Snapshot.ModuleName);
            await Assert.ThrowsAsync<InvalidOperationException>(() => Add("A.second"));
            var b = await Add("B.first");
            await Assert.ThrowsAsync<InvalidOperationException>(() => Add("C.first"));
            Assert.Single(logs.Entries, e => e.Level == LogLevel.Warning);
            a.Cancel();
            await a.Completion.WaitAsync(Limit);
            var a2 = await Add("A.second");
            b.Cancel();
            await b.Completion.WaitAsync(Limit);
            a2.Cancel();
            await a2.Completion.WaitAsync(Limit);
            Assert.Equal(["A.second", "B.first"], center.GetHistory().Select(s => s.Id));
            Assert.Empty(center.GetActive());
        } finally { await host.StopAsync(Limit); }
    }
}
