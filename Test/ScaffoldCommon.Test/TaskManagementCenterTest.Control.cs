using Quartz;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Background;
using Scaffold.TaskManagementCenter;

namespace ScaffoldCommon.Test;

public sealed partial class TaskManagementCenterTest {
    [Fact]
    public async Task BackgroundPauseLetsLaterWorkRunAndKeepsPausedPlansCancellable() {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocker = await _center.ScheduleAsync("busy", new TaskSchedule.Background(), async token => {
            entered.SetResult();
            await release.Task.WaitAsync(token);
        });
        try {
            await entered.Task.WaitAsync(Limit);
            Assert.False(await blocker.PauseAsync());
            var paused = await _center.ScheduleAsync("paused", new TaskSchedule.Background(WorkPriority.High), _ => Task.CompletedTask);
            var cancelled = await _center.ScheduleAsync("cancel", new TaskSchedule.Background(), _ => throw new IOException());
            Assert.True(await paused.PauseAsync());
            Assert.True(await cancelled.PauseAsync());
            var other = await _center.ScheduleAsync("other", new TaskSchedule.Background(WorkPriority.Low), _ => Task.CompletedTask);
            release.SetResult();
            Assert.Equal(ScheduledTaskState.Succeeded, (await other.Completion.WaitAsync(Limit)).State);
            Assert.Equal(ScheduledTaskState.Paused, paused.Snapshot.State);
            Assert.Null(paused.Snapshot.NextRunTime);
            Assert.True(cancelled.Cancel());
            Assert.Equal(ScheduledTaskState.Cancelled, (await cancelled.Completion.WaitAsync(Limit)).State);
            Assert.True(await paused.ResumeAsync());
            Assert.Equal(1, (await paused.Completion.WaitAsync(Limit)).RunCount);
            Assert.False(await paused.PauseAsync());
        } finally { release.TrySetResult(); }
    }

    [Fact]
    public async Task SlowSubscriberDoesNotHoldUpWorkAndHostClosesStream() {
        using var deadline = new CancellationTokenSource(Limit);
        await using var reader = _center.WatchAsync(deadline.Token).GetAsyncEnumerator();
        var first = reader.MoveNextAsync();
        for (int i = 0; i < 60; i++) {
            var item = await _center.ScheduleAsync($"updates.{i}", new TaskSchedule.Background(), _ => Task.CompletedTask);
            await item.WaitAsync(deadline.Token);
        }
        Assert.True(await first);
        await _host.StopAsync(deadline.Token);
        var count = 0;
        TaskSnapshot? last = null;
        while (await reader.MoveNextAsync()) {
            count++;
            last = reader.Current;
        }
        Assert.InRange(count, 1, 128);
        Assert.Equal("updates.59", last?.Id);
        Assert.Equal(ScheduledTaskState.Succeeded, last?.State);
    }

    [Fact]
    public async Task MonitorReflectsQuartzPauseAndRunningJobReportsItsNextFire() {
        using var stop = new CancellationTokenSource(Limit);
        var scheduler = await _host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
        var rule = new TaskSchedule.Interval(TimeSpan.FromMinutes(1), StartAt: DateTimeOffset.UtcNow.AddMinutes(1));
        var external = await _center.ScheduleAsync("external", rule, _ => Task.CompletedTask);
        var trigger = new TriggerKey(external.Snapshot.RegistrationId!, "Scaffold.TaskManagementCenter");
        await scheduler.PauseTrigger(trigger);
        while (external.Snapshot.State != ScheduledTaskState.Paused) await Task.Delay(30, stop.Token);
        Assert.Null(external.Snapshot.NextRunTime);
        Assert.True(await external.ResumeAsync(stop.Token));
        Assert.NotNull(external.Snapshot.NextRunTime);

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = await _center.ScheduleAsync("running", new TaskSchedule.Interval(TimeSpan.FromSeconds(20)), async token => {
            entered.TrySetResult();
            await release.Task.WaitAsync(token);
        });
        try {
            await entered.Task.WaitAsync(stop.Token);
            Assert.True(running.Snapshot.NextRunTime > DateTimeOffset.UtcNow);
            Assert.True(await running.PauseAsync(stop.Token));
            Assert.Equal(ScheduledTaskState.Running, running.Snapshot.State);
            release.SetResult();
            while (running.Snapshot.State != ScheduledTaskState.Paused) await Task.Delay(20, stop.Token);
            Assert.True(await running.ResumeAsync(stop.Token));
            Assert.NotNull(running.Snapshot.NextRunTime);
        } finally { release.TrySetResult(); }
    }

    [Fact]
    public async Task WaitAsyncRejectsBackgroundToOnceToQueuedBackgroundCycle() {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ITaskHandle? queued = null;
        var parent = await _center.ScheduleAsync("A", new TaskSchedule.Background(), async token => {
            var middle = await _center.ScheduleAsync("B", new TaskSchedule.Once(DateTimeOffset.UtcNow), async inner => {
                await start.Task.WaitAsync(Limit);
                queued = await _center.ScheduleAsync("C", new TaskSchedule.Background(), _ => Task.CompletedTask);
                await queued.WaitAsync(inner).WaitAsync(Limit);
            });
            var wait = middle.WaitAsync(token);
            start.SetResult();
            var result = await wait.WaitAsync(Limit);
            Assert.IsType<InvalidOperationException>(result.LastError);
        });
        Assert.Equal(ScheduledTaskState.Succeeded, (await parent.Completion.WaitAsync(Limit)).State);
        Assert.Equal(ScheduledTaskState.Succeeded, (await queued!.Completion.WaitAsync(Limit)).State);
    }

    [Fact]
    public async Task CancellingAWaitRemovesTheDependencyButKeepsTargetRunning() {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reverse = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var a = await _center.ScheduleAsync("wait.a", new TaskSchedule.Once(DateTimeOffset.UtcNow), async token => {
            await ready.Task.WaitAsync(token);
            using var timeout = new CancellationTokenSource();
            var target = _center.Find("wait.b")!;
            var wait = target.WaitAsync(timeout.Token);
            timeout.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
            reverse.SetResult();
            await Task.Delay(100, token);
        });
        var b = await _center.ScheduleAsync("wait.b", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1), async token => {
            ready.SetResult();
            await reverse.Task.WaitAsync(token);
            Assert.Equal(ScheduledTaskState.Succeeded, (await a.WaitAsync(token)).State);
        });
        Assert.Equal(ScheduledTaskState.Succeeded, (await b.Completion.WaitAsync(Limit)).State);
    }

    [Fact]
    public async Task TimedPauseDoesNotConsumeWorkersAndOverdueResumeKeepsLatenessPolicy() {
        var due = DateTimeOffset.UtcNow.AddMilliseconds(400);
        var plan = await _center.ScheduleAsync("timed", new TaskSchedule.Once(due, new OnceWorkOptions(TimeSpan.Zero)),
            _ => throw new InvalidOperationException());
        Assert.Equal(due, plan.Snapshot.NextRunTime);
        Assert.True(await plan.PauseAsync());
        Assert.False(await plan.PauseAsync());
        Assert.Equal(ScheduledTaskState.Paused, plan.Snapshot.State);
        Assert.Null(plan.Snapshot.NextRunTime);
        await Task.Delay(550);
        Assert.False(plan.Completion.IsCompleted);
        var other = await _center.ScheduleAsync("other", new TaskSchedule.Once(DateTimeOffset.UtcNow), _ => Task.CompletedTask);
        Assert.Equal(ScheduledTaskState.Succeeded, (await other.Completion.WaitAsync(Limit)).State);
        Assert.True(await plan.ResumeAsync());
        Assert.Equal(ScheduledTaskState.Skipped, (await plan.Completion.WaitAsync(Limit)).State);
        Assert.Null(plan.Snapshot.NextRunTime);
        Assert.False(await plan.ResumeAsync());
    }

    [Fact]
    public async Task DailyUsesActualQueueDueTimeAndCanBeCancelledWhilePaused() {
        var time = TimeOnly.FromDateTime(DateTime.UtcNow.AddMilliseconds(600));
        var daily = await _center.ScheduleAsync("daily", new TaskSchedule.Daily(time,
            new DailyWorkOptions { TimeZone = TimeZoneInfo.Utc }), _ => Task.CompletedTask);
        var first = daily.Snapshot.NextRunTime!.Value;
        Assert.Equal(time, TimeOnly.FromDateTime(first.UtcDateTime));
        using var stop = new CancellationTokenSource(Limit);
        while (!(daily.Snapshot.NextRunTime > first)) await Task.Delay(20, stop.Token);
        Assert.Equal(first.AddDays(1), daily.Snapshot.NextRunTime);
        Assert.True(await daily.PauseAsync());
        Assert.True(await daily.ResumeAsync());
        Assert.Equal(first.AddDays(1), daily.Snapshot.NextRunTime);
        Assert.True(await daily.PauseAsync());
        Assert.True(daily.Cancel());
        var result = await daily.WaitAsync(stop.Token);
        Assert.Equal(ScheduledTaskState.Cancelled, result.State);
        Assert.Null(result.NextRunTime);
        Assert.Equal(1, result.RunCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PauseUsesTheOriginalQuartzTriggerAndDoesNotAffectReusedId(bool cron) {
        var start = DateTimeOffset.UtcNow.AddMinutes(5);
        TaskSchedule rule = cron ? new TaskSchedule.Cron("0 0 2 * * ?", TimeZoneInfo.Utc)
            : new TaskSchedule.Interval(TimeSpan.FromSeconds(5), StartAt: start);
        var plan = await _center.ScheduleAsync("native", rule, _ => Task.CompletedTask);
        var scheduler = await _host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
        var trigger = new TriggerKey(plan.Snapshot.RegistrationId!, "Scaffold.TaskManagementCenter");
        var first = (await scheduler.GetTrigger(trigger))!.NextFireTimeUtc;
        Assert.NotNull(first);
        Assert.Equal(first, plan.Snapshot.NextRunTime);
        Assert.True(await plan.PauseAsync());
        Assert.Equal(TriggerState.Paused, await scheduler.GetTriggerState(trigger));
        Assert.Equal(ScheduledTaskState.Paused, plan.Snapshot.State);
        Assert.Null(plan.Snapshot.NextRunTime);
        Assert.True(await plan.ResumeAsync());
        Assert.Equal(first, plan.Snapshot.NextRunTime);
        Assert.Equal(ScheduledTaskState.Waiting, plan.Snapshot.State);
        Assert.True(await plan.PauseAsync());
        plan.Cancel();
        Assert.Equal(ScheduledTaskState.Cancelled, (await plan.Completion.WaitAsync(Limit)).State);
        var replacement = await _center.ScheduleAsync("native", rule, _ => Task.CompletedTask);
        Assert.NotEqual(plan.Snapshot.RegistrationId, replacement.Snapshot.RegistrationId);
        Assert.False(await plan.ResumeAsync());
        Assert.False(await plan.PauseAsync());
        Assert.Equal(ScheduledTaskState.Waiting, replacement.Snapshot.State);
    }

    [Fact]
    public async Task SubscribersSeeOrderedIndependentSnapshotsAndFinalIdRelease() {
        using var deadline = new CancellationTokenSource(Limit);
        await using var first = _center.WatchAsync(deadline.Token).GetAsyncEnumerator();
        await using var second = _center.WatchAsync(deadline.Token).GetAsyncEnumerator();
        var reading = first.MoveNextAsync();
        var readingOther = second.MoveNextAsync();
        var plan = await _center.ScheduleAsync("watch", new TaskSchedule.Once(DateTimeOffset.UtcNow.AddDays(1),
            new OnceWorkOptions { OnFailure = _ => throw new IOException() }), _ => Task.CompletedTask);
        Assert.True(await reading);
        Assert.True(await readingOther);
        Assert.Equal(first.Current, second.Current);
        Assert.Null(Assert.IsType<TaskSchedule.Once>(first.Current.Schedule).Options!.OnFailure);
        Assert.True(await plan.PauseAsync());
        Assert.True(await plan.ResumeAsync());
        plan.Cancel();
        foreach (var state in new[] { ScheduledTaskState.Paused, ScheduledTaskState.Waiting,
                     ScheduledTaskState.Cancelling, ScheduledTaskState.Cancelled }) {
            Assert.True(await first.MoveNextAsync());
            Assert.Equal(state, first.Current.State);
            Assert.Equal(plan.Snapshot.RegistrationId, first.Current.RegistrationId);
        }
        Assert.Null(_center.Find("watch"));
        Assert.True(await second.MoveNextAsync());
        Assert.Equal(ScheduledTaskState.Paused, second.Current.State);
        deadline.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first.MoveNextAsync().AsTask());
    }
}
