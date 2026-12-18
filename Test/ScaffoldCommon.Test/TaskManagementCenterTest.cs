using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quartz;
using Scaffold.DependencyInjection.Background;
using Scaffold.DependencyInjection.Shared;
using Scaffold.TaskManagementCenter;

namespace ScaffoldCommon.Test;

public sealed class TaskManagementCenterTest : IAsyncLifetime {
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);
    private readonly IHost _host;
    private readonly ITaskManagementCenter _center;
    private readonly List<string> _events = [];

    public TaskManagementCenterTest() {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddScoped(_ => new ScopedJob(_events));
        builder.Services.AddTaskManagementCenter().AddTaskManagementCenter().AddSharedService();
        _host = builder.Build();
        _center = _host.Services.GetRequiredService<ITaskManagementCenter>();
    }

    public Task InitializeAsync() => _host.StartAsync();

    private sealed class ScopedJob(List<string> events) : IJob, IAsyncDisposable {
        public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) {
            events.Add(context.JobDetail.Key.Name);
            return ValueTask.CompletedTask;
        }

        public ValueTask DisposeAsync() {
            events.Add("disposed");
            return ValueTask.CompletedTask;
        }
    }

    public async Task DisposeAsync() {
        try { await _host.StopAsync(Limit); }
        finally { await ((IAsyncDisposable)_host).DisposeAsync(); }
    }

    [Fact]
    public async Task ChildAndHostShareRegistrationCancellationAndIdReuse() {
        var shared = _host.Services.GetRequiredService<SharedServiceCollection>();
        using var child = shared.AddToChild(new ServiceCollection(), _host.Services).BuildServiceProvider();
        var module = child.GetRequiredService<ITaskManagementCenter>();
        Assert.Same(_center, module);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = await module.ScheduleAsync("test.run", new TaskSchedule.Background(), async token => {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        });
        await started.Task.WaitAsync(Limit);
        Assert.Equal(ScheduledTaskState.Running, Assert.Single(_center.GetActive()).State);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _center.ScheduleAsync("test.run", new TaskSchedule.Once(DateTimeOffset.UtcNow), _ => Task.CompletedTask));
        Assert.True(_center.Cancel("test.run"));
        Assert.Equal(ScheduledTaskState.Cancelled, (await first.Completion.WaitAsync(Limit)).State);
        var next = await module.ScheduleAsync("test.run", new TaskSchedule.Background(), _ => Task.CompletedTask);
        Assert.False(first.Cancel());
        Assert.Equal(ScheduledTaskState.Succeeded, (await next.Completion.WaitAsync(Limit)).State);
        Assert.Null(_center.Find("test.run"));
    }

    [Fact]
    public async Task TypedQuartzJobUsesOneScopePerExecution() {
        var job = await _center.ScheduleAsync<ScopedJob>("report", new TaskSchedule.Interval(TimeSpan.FromMilliseconds(80), 2));
        Assert.Equal(ScheduledTaskState.Succeeded, (await job.Completion.WaitAsync(Limit)).State);
        Assert.Equal(["report", "disposed", "report", "disposed"], _events);
    }

    [Fact]
    public async Task CancelledQueuedWorkIsRemovedBeforeItCanRun() {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = await _center.ScheduleAsync("first", new TaskSchedule.Background(), async token => {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        });
        await started.Task.WaitAsync(Limit);
        var queued = await _center.ScheduleAsync("second", new TaskSchedule.Background(), _ => throw new InvalidOperationException());
        Assert.True(queued.Cancel());
        Assert.Equal(ScheduledTaskState.Cancelled, (await queued.Completion.WaitAsync(Limit)).State);
        Assert.Equal(0, queued.Snapshot.RunCount);
        running.Cancel();
        await running.Completion.WaitAsync(Limit);
    }

    [Fact]
    public async Task OnceDistinguishesSkippedFailedAndSuccessful() {
        var at = DateTimeOffset.UtcNow.AddMinutes(-1);
        var skipped = await _center.ScheduleAsync("late", new TaskSchedule.Once(at, new OnceWorkOptions(TimeSpan.Zero)),
            _ => throw new InvalidOperationException());
        var failed = await _center.ScheduleAsync("fail", new TaskSchedule.Once(at), _ => throw new FormatException());
        var ok = await _center.ScheduleAsync("ok", new TaskSchedule.Once(at), _ => Task.CompletedTask);
        Assert.Equal(ScheduledTaskState.Skipped, (await skipped.Completion.WaitAsync(Limit)).State);
        Assert.Equal(0, skipped.Snapshot.RunCount);
        Assert.Equal(ScheduledTaskState.Failed, (await failed.Completion.WaitAsync(Limit)).State);
        Assert.IsType<FormatException>(failed.Snapshot.LastError);
        Assert.Equal(1, failed.Snapshot.FailureCount);
        Assert.Equal(ScheduledTaskState.Succeeded, (await ok.Completion.WaitAsync(Limit)).State);
    }

    [Fact]
    public async Task DailyCanBeStoppedByCallerToken() {
        using var stop = new CancellationTokenSource();
        var fired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var daily = await _center.ScheduleAsync("daily",
            new TaskSchedule.Daily(TimeOnly.FromDateTime(DateTime.UtcNow.AddMilliseconds(500)),
                new DailyWorkOptions { TimeZone = TimeZoneInfo.Utc }), _ => {
                fired.SetResult();
                return Task.CompletedTask;
            }, stop.Token);
        await fired.Task.WaitAsync(Limit);
        Assert.False(daily.Completion.IsCompleted);
        stop.Cancel();
        Assert.Equal(ScheduledTaskState.Cancelled, (await daily.Completion.WaitAsync(Limit)).State);
        Assert.Equal(1, daily.Snapshot.RunCount);
    }

    [Fact]
    public async Task DailyTimeoutIsRecordedBeforeNextDay() {
        var notified = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var options = new DailyWorkOptions {
            TimeZone = TimeZoneInfo.Utc,
            RunTimeout = TimeSpan.FromMilliseconds(60),
            OnFailure = _ => notified.TrySetResult()
        };
        var plan = await _center.ScheduleAsync("timeout",
            new TaskSchedule.Daily(TimeOnly.FromDateTime(DateTime.UtcNow.AddMilliseconds(500)), options),
            token => Task.Delay(Timeout.InfiniteTimeSpan, token));
        await notified.Task.WaitAsync(Limit);
        var snapshot = plan.Snapshot;
        Assert.Equal(ScheduledTaskState.Waiting, snapshot.State);
        Assert.Equal(1, snapshot.FailureCount);
        Assert.IsType<TimeoutException>(snapshot.LastError);
        plan.Cancel();
        Assert.Equal(ScheduledTaskState.Cancelled, (await plan.Completion.WaitAsync(Limit)).State);
    }

    [Fact]
    public async Task QuartzRunsExactCountWithoutOverlapAndCanContinueAfterFailure() {
        var concurrent = 0;
        var calls = 0;
        var overlap = false;
        var handle = await _center.ScheduleAsync("ticks", new TaskSchedule.Interval(TimeSpan.FromMilliseconds(40), 3),
            async token => {
                if (Interlocked.Increment(ref concurrent) != 1) overlap = true;
                try {
                    if (Interlocked.Increment(ref calls) == 1) throw new FormatException();
                    await Task.Delay(90, token);
                } finally { Interlocked.Decrement(ref concurrent); }
            });
        var result = await handle.Completion.WaitAsync(Limit);
        Assert.Equal(ScheduledTaskState.Succeeded, result.State);
        Assert.Equal(3, calls);
        Assert.Equal(3, result.RunCount);
        Assert.Equal(1, result.FailureCount);
        Assert.False(overlap);
        Assert.Empty(_center.GetActive());
    }

    [Fact]
    public async Task InvalidScheduleReleasesIdAndStopOnFailureRemovesJob() {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _center.ScheduleAsync("invalid", new TaskSchedule.Interval(TimeSpan.Zero), _ => Task.CompletedTask));
        Assert.Empty(_center.GetActive());
        var plan = await _center.ScheduleAsync("invalid",
            new TaskSchedule.Interval(TimeSpan.FromSeconds(1), StopOnFailure: true), _ => throw new FormatException());
        var result = await plan.Completion.WaitAsync(Limit);
        Assert.Equal(ScheduledTaskState.Failed, result.State);
        Assert.IsType<FormatException>(result.LastError);
        var scheduler = await _host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
        Assert.False(await scheduler.Exists(new JobKey("invalid", "Scaffold.TaskManagementCenter")));
    }

    [Fact]
    public async Task HostStopsRunningQuartzAndPendingPlans() {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cron = await _center.ScheduleAsync("cron", new TaskSchedule.Cron("0/1 * * * * ?"), async token => {
            entered.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        });
        var pending = await _center.ScheduleAsync("future", new TaskSchedule.Once(DateTimeOffset.UtcNow.AddDays(2)),
            _ => throw new InvalidOperationException());
        await entered.Task.WaitAsync(Limit);
        await _host.StopAsync(Limit);
        Assert.Equal(ScheduledTaskState.Cancelled, (await cron.Completion.WaitAsync(Limit)).State);
        Assert.Equal(ScheduledTaskState.Cancelled, (await pending.Completion.WaitAsync(Limit)).State);
        Assert.Empty(_center.GetActive());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _center.ScheduleAsync("new", new TaskSchedule.Background(), _ => Task.CompletedTask));
    }
}
