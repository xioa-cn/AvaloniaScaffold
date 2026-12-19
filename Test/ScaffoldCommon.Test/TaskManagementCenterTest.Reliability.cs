using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quartz;
using Scaffold.DependencyInjection.Background;
using Scaffold.TaskManagementCenter;

namespace ScaffoldCommon.Test;

public sealed partial class TaskManagementCenterTest {
    [Fact]
    public async Task ModuleStopClosesRegistrationUntilAllHandlesExitAndModuleReopens() {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var plan = await _center.ScheduleAsync("A.Driver", new TaskSchedule.Background(), async _ => {
            await Assert.ThrowsAsync<InvalidOperationException>(() => _center.StopModuleAsync("A"));
            entered.SetResult();
            await release.Task.WaitAsync(Limit);
        });
        Task<ITaskHandle> Add(string id) => _center.ScheduleAsync(id,
            new TaskSchedule.Once(DateTimeOffset.UtcNow.AddHours(1)), _ => Task.CompletedTask);
        try {
            await entered.Task.WaitAsync(Limit);
            using var stopWaiting = new CancellationTokenSource();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _center.StopModuleAsync("A", new CancellationToken(true)));
            await Add("A.Pending");
            var stop = _center.StopModuleAsync("A", stopWaiting.Token);
            await Assert.ThrowsAsync<InvalidOperationException>(() => Add("A.New"));
            Assert.Throws<InvalidOperationException>(() => _center.StartModule("A"));
            stopWaiting.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stop);
            await Assert.ThrowsAsync<InvalidOperationException>(() => Add("A.New"));
            var other = await Add("AA.Pending");
            release.TrySetResult();
            Assert.Equal(ScheduledTaskState.Cancelled, (await plan.Completion.WaitAsync(Limit)).State);
            await _center.StopModuleAsync("A").WaitAsync(Limit);
            await Assert.ThrowsAsync<InvalidOperationException>(() => Add("A.Driver"));
            Assert.True(_center.StartModule("A"));
            Assert.False(_center.StartModule("A"));
            await Add("A.Driver");
            Assert.Same(other, _center.Find("AA.Pending"));
            Assert.Empty(await _center.StopModuleAsync("Empty"));
            await Assert.ThrowsAsync<InvalidOperationException>(() => Add("Empty.New"));
            Assert.True(_center.StartModule("Empty"));
        } finally { release.TrySetResult(); }
    }

    [Fact]
    public async Task UniformTimeoutCoversAllSchedulesAndLeavesOriginalOptionsUnchanged() {
        await Check(new TaskSchedule.Background());
        var original = new OnceWorkOptions { RunTimeout = TimeSpan.FromMinutes(2) };
        await Check(new TaskSchedule.Once(DateTimeOffset.UtcNow, original));
        Assert.Equal(TimeSpan.FromMinutes(2), original.RunTimeout);
        await Check(new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1));
        await Check(new TaskSchedule.Cron("0/1 * * * * ?") { MaxConsecutiveFailures = 1 });
        await Check(new TaskSchedule.Daily(TimeOnly.FromDateTime(DateTime.UtcNow.AddMilliseconds(500)),
            new DailyWorkOptions { TimeZone = TimeZoneInfo.Utc }) { MaxConsecutiveFailures = 1 });

        async Task Check(TaskSchedule rule) {
            var plan = await _center.ScheduleAsync("limit", rule with { RunTimeout = TimeSpan.FromMilliseconds(80) },
                token => Task.Delay(Timeout.InfiniteTimeSpan, token));
            var final = await plan.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Failed, final.State);
            Assert.IsType<TimeoutException>(final.LastError);
            Assert.Equal(1, final.RunCount);
            Assert.Equal(1, final.FailureCount);
            Assert.Equal(1, final.ConsecutiveFailures);
            Assert.Null(_center.Find("limit"));
        }
    }

    [Fact]
    public async Task DeadlineDoesNotReleaseAnUncooperativeDriverAndExternalCancelStillWins() {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handle = await _center.ScheduleAsync("blocking", new TaskSchedule.Interval(TimeSpan.FromMilliseconds(40), 1) {
            RunTimeout = TimeSpan.FromMilliseconds(70)
        }, async token => {
            using var registration = token.Register(() => entered.TrySetResult());
            await release.Task.WaitAsync(Limit);
            token.ThrowIfCancellationRequested();
        });
        try {
            await entered.Task.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Running, handle.Snapshot.State);
            Assert.False(handle.Completion.IsCompleted);
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _center.ScheduleAsync("blocking", new TaskSchedule.Background(), _ => Task.CompletedTask));
        } finally { release.TrySetResult(); }
        Assert.IsType<TimeoutException>((await handle.Completion.WaitAsync(Limit)).LastError);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var next = await _center.ScheduleAsync("blocking", new TaskSchedule.Background { RunTimeout = TimeSpan.FromMinutes(1) },
            async token => {
                started.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            });
        await started.Task.WaitAsync(Limit);
        next.Cancel();
        var cancelled = await next.Completion.WaitAsync(Limit);
        Assert.Equal(ScheduledTaskState.Cancelled, cancelled.State);
        Assert.Equal(0, cancelled.FailureCount);
    }

    [Fact]
    public async Task FailureThresholdResetsOnSuccessAndAlsoBoundsImmediateRetries() {
        var rule = new TaskSchedule.Interval(TimeSpan.FromMilliseconds(80)) { MaxConsecutiveFailures = 2 };
        var calls = 0;
        var plan = await _center.ScheduleAsync("threshold", rule, _ =>
            ++calls == 2 ? Task.CompletedTask : throw new IOException());
        var final = await plan.Completion.WaitAsync(Limit);
        Assert.Equal(ScheduledTaskState.Failed, final.State);
        Assert.Equal(4, final.RunCount);
        Assert.Equal(3, final.FailureCount);
        Assert.Equal(2, final.ConsecutiveFailures);
        var observer = new ObserveJob();
        var scheduler = await _host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
        scheduler.ListenerManager.AddJobListener(observer);
        var retry = await _center.ScheduleAsync("threshold.retry", rule, _ =>
            throw new JobExecutionException("retry") { RefireImmediately = true });
        var stopped = await retry.Completion.WaitAsync(Limit);
        Assert.Equal(ScheduledTaskState.Failed, stopped.State);
        Assert.Equal(2, stopped.RunCount);
        Assert.Equal(2, stopped.FailureCount);
        Assert.Null(stopped.CleanupError);
        var instruction = await observer.Seen.Task.WaitAsync(Limit);
        Assert.NotNull(instruction);
        Assert.True(instruction.UnscheduleFiringTrigger);
        Assert.Same(stopped.LastError, instruction.InnerException);
    }

    [Fact]
    public async Task RecurringJobExceptionStopsWithoutWaitingForFutureTriggers() {
        var rule = new TaskSchedule.Interval(TimeSpan.FromMilliseconds(80)) { MaxConsecutiveFailures = 2 };
        var plan = await _center.ScheduleAsync("repeating.error", rule, _ => throw new JobExecutionException("offline"));
        var final = await plan.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(ScheduledTaskState.Failed, final.State);
        Assert.Equal(2, final.FailureCount);
        Assert.Null(final.CleanupError);
    }

    [Fact]
    public async Task RegistrationConflictLeavesUnrelatedQuartzJobIntact() {
        var scheduler = await _host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
        var key = new JobKey("foreign", "Scaffold.TaskManagementCenter");
        var foreign = JobBuilder.Create<InstructionJob>().WithIdentity(key).Build();
        var trigger = TriggerBuilder.Create().ForJob(key).StartAt(DateTimeOffset.UtcNow.AddDays(1)).Build();
        await scheduler.ScheduleJob(foreign, trigger);
        try {
            await Assert.ThrowsAsync<ObjectAlreadyExistsException>(() => _center.ScheduleAsync(key.Name,
                new TaskSchedule.Interval(TimeSpan.FromSeconds(1)), _ => Task.CompletedTask));
            Assert.Null(_center.Find(key.Name));
            Assert.NotNull(await scheduler.GetJobDetail(key));
            Assert.NotNull(await scheduler.GetTrigger(trigger.Key));
        } finally { await scheduler.DeleteJob(key); }
    }

    [Fact]
    public async Task InvalidLimitsCannotReserveTaskId() {
        Task<ITaskHandle> Add(TaskSchedule rule) => _center.ScheduleAsync("bad.limit", rule, _ => Task.CompletedTask);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Add(new TaskSchedule.Background { RunTimeout = TimeSpan.Zero }));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Add(new TaskSchedule.Cron("0/1 * * * * ?") { RunTimeout = TimeSpan.MaxValue }));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Add(new TaskSchedule.Interval(TimeSpan.FromSeconds(1)) { MaxConsecutiveFailures = 0 }));
        await Assert.ThrowsAsync<ArgumentException>(() => Add(new TaskSchedule.Background { MaxConsecutiveFailures = 1 }));
        Assert.Null(_center.Find("bad.limit"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task QuartzRollbackRemovesOnlyItsCommittedJob(bool cancel) {
        var host = BuildTestHost(1);
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var scheduler = Assert.IsType<TestScheduler>(await host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler());
            var key = new JobKey("rollback", "Scaffold.TaskManagementCenter");
            var failure = new IOException("登记确认失败");
            using var stop = new CancellationTokenSource();
            var calls = 0;
            scheduler.AfterStore = async () => {
                Assert.NotNull(await scheduler.GetJobDetail(key));
                await Task.Delay(150);
                if (cancel) {
                    stop.Cancel();
                    stop.Token.ThrowIfCancellationRequested();
                }
                throw failure;
            };
            var registration = center.ScheduleAsync(key.Name, new TaskSchedule.Interval(TimeSpan.FromSeconds(10)), _ => {
                Interlocked.Increment(ref calls);
                return Task.CompletedTask;
            }, stop.Token);
            if (cancel) await Assert.ThrowsAnyAsync<OperationCanceledException>(() => registration);
            else Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => registration));
            Assert.Equal(0, calls);
            Assert.Null(center.Find(key.Name));
            Assert.Null(await scheduler.GetJobDetail(key));
            Assert.Equal(2, scheduler.Attempts);
            scheduler.AfterStore = null;
            var next = await center.ScheduleAsync(key.Name, new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1),
                _ => Task.CompletedTask);
            Assert.Equal(ScheduledTaskState.Succeeded, (await next.Completion.WaitAsync(Limit)).State);
        } finally { await host.StopAsync(Limit); }
    }

    [Fact]
    public async Task CancellationWarningDoesNotReleaseRunningWork() {
        using var logs = new TestLogFactory();
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration["TaskManagement:CancellationWarningAfter"] = "00:00:00.100";
        builder.Services.AddQuartz(q => q.ConfigureScheduler(o => o.InstanceName = "cancel-warning-test"));
        builder.Services.AddTaskManagementCenter(logs);
        var host = builder.Build();
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var handle = await center.ScheduleAsync("driver.slow", new TaskSchedule.Background(), async _ => {
                entered.SetResult();
                await release.Task.WaitAsync(Limit);
            });
            await entered.Task.WaitAsync(Limit);
            Assert.True(handle.Cancel());
            Assert.False(handle.Cancel());
            using var deadline = new CancellationTokenSource(Limit);
            while (!logs.Entries.Any(x => x.Level == LogLevel.Warning)) await Task.Delay(20, deadline.Token);
            Assert.False(handle.Completion.IsCompleted);
            Assert.Same(handle, center.Find("driver.slow"));
            Assert.Equal(ScheduledTaskState.Cancelling, handle.Snapshot.State);
            release.SetResult();
            Assert.Equal(ScheduledTaskState.Cancelled, (await handle.Completion.WaitAsync(Limit)).State);
            Assert.Single(logs.Entries, x => x.Level == LogLevel.Warning && x.Message.Contains("driver.slow"));
        } finally {
            release.TrySetResult();
            await host.StopAsync(Limit);
        }
    }

    [Fact]
    public async Task FaultyHostLoggerCannotStopQueueOrNotificationConsumer() {
        using var logs = new TestLogFactory();
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton<ILoggerFactory>(logs);
        builder.Services.AddBackgroundWork().AddScheduledTimeWork(1, 1);
        var host = builder.Build();
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            var queue = host.Services.GetRequiredService<IBackgroundWorkQueue>();
            var scheduled = host.Services.GetRequiredService<IScheduledTimeWork>();
            logs.ThrowOnWrite = true;
            await Assert.ThrowsAsync<IOException>(() => queue.EnqueueAsync(_ => throw new IOException()).WaitAsync(Limit));
            await queue.EnqueueAsync(_ => Task.CompletedTask).WaitAsync(Limit);
            var notified = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            foreach (var callback in new Action<OnceWorkFailure>[] { _ => throw new IOException(), _ => notified.SetResult() }) {
                await Assert.ThrowsAsync<FormatException>(() => scheduled.ScheduleOnceAsync(DateTimeOffset.UtcNow,
                    _ => throw new FormatException(), default, new OnceWorkOptions { OnFailure = callback }).WaitAsync(Limit));
            }
            await notified.Task.WaitAsync(Limit);
        } finally {
            logs.ThrowOnWrite = false;
            await host.StopAsync(Limit);
        }
    }
}
