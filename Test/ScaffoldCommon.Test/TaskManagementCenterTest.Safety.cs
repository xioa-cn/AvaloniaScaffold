using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quartz;
using Scaffold.DependencyInjection.Background;
using Scaffold.TaskManagementCenter;

namespace ScaffoldCommon.Test;

public sealed partial class TaskManagementCenterTest {
    /// <summary>四个执行位置都在等后台任务，后台再等待同池排队任务时应拒绝最后一条边，不能靠测试超时解锁。</summary>
    /// <param name="quartz">为 true 时使用四个 Quartz 执行位置，否则使用四个定点工作线程。</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IndirectPoolCycleReleasesAllWorkersWithoutCancellation(bool quartz) {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddScaffoldQuartz(q => {
            q.ConfigureScheduler(o => o.InstanceName = "pool-cycle");
            q.UseDefaultThreadPool(4);
        });
        builder.Services.AddScheduledTimeWork(4).AddTaskManagementCenter();
        var host = builder.Build();
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            TaskSchedule Rule() => quartz ? new TaskSchedule.Interval(TimeSpan.FromSeconds(1), Count: 1)
                : new TaskSchedule.Once(DateTimeOffset.UtcNow);
            var busy = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var queued = new TaskCompletionSource<ITaskHandle>(TaskCreationOptions.RunContinuationsAsynchronously);
            var count = 0;
            var middle = await center.ScheduleAsync("bridge", new TaskSchedule.Background(), async token => {
                var child = await queued.Task.WaitAsync(token);
                await child.WaitAsync(token);
            });
            var parents = await Task.WhenAll(Enumerable.Range(0, 4).Select(i =>
                center.ScheduleAsync($"parent.{i}", Rule(), async token => {
                    var waiting = middle.WaitAsync(token);
                    if (Interlocked.Increment(ref count) == 4) busy.SetResult();
                    await waiting;
                })));
            await busy.Task.WaitAsync(Limit);
            var child = await center.ScheduleAsync("queued", Rule(), _ => Task.CompletedTask);
            queued.SetResult(child);
            Assert.IsType<InvalidOperationException>((await middle.Completion.WaitAsync(Limit)).LastError);
            var results = await Task.WhenAll(parents.Append(child).Select(h => h.Completion)).WaitAsync(Limit);
            Assert.All(results, result => Assert.Equal(ScheduledTaskState.Succeeded, result.State));
            Assert.Empty(center.GetActive());
        } finally { await host.StopAsync(Limit); }
    }

    /// <summary>先登记后台到定点的等待，后来的定点回调也不能经后台间接等待同池尚未执行的任务。</summary>
    [Fact]
    public async Task IndirectPoolCycleIsDetectedWhenTheQueuedDependencyComesFirst() {
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var child = await _center.ScheduleAsync("later", new TaskSchedule.Once(DateTimeOffset.UtcNow.AddHours(1)),
            _ => Task.CompletedTask);
        var middle = await _center.ScheduleAsync("bridge", new TaskSchedule.Background(), async token => {
            var wait = child.WaitAsync(token);
            waiting.SetResult();
            await wait;
        });
        try {
            await waiting.Task.WaitAsync(Limit);
            var parent = await _center.ScheduleAsync("parent", new TaskSchedule.Once(DateTimeOffset.UtcNow),
                token => middle.WaitAsync(token));
            Assert.IsType<InvalidOperationException>((await parent.Completion.WaitAsync(Limit)).LastError);
        } finally { child.Cancel(); }
        Assert.Equal(ScheduledTaskState.Succeeded, (await middle.Completion.WaitAsync(Limit)).State);
    }

    /// <summary>检查通知等待业务与业务停止模块两个方向。先登记的等待应正常结束，后登记的环路应立即被拒绝。</summary>
    /// <param name="stopFirst">为 true 时由业务先发起模块停止，否则通知先登记等待。</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NotificationAndModuleStopDetectReverseWaitInEitherOrder(bool stopFirst) {
        using var deadline = new CancellationTokenSource(Limit);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var begin = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopping = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callback = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker = await _center.ScheduleAsync("B.worker", new TaskSchedule.Background(), async _ => {
            await begin.Task.WaitAsync(deadline.Token);
            var stop = _center.StopModuleAsync("A", deadline.Token);
            stopping.SetResult();
            await stop;
        });
        var options = new OnceWorkOptions {
            OnFailureAsync = async (_, _) => {
                if (stopFirst) {
                    entered.SetResult();
                    await stopping.Task.WaitAsync(deadline.Token);
                }
                var wait = worker.WaitAsync(deadline.Token);
                if (!stopFirst) entered.SetResult();
                callback.SetResult(await Record.ExceptionAsync(() => wait));
            }
        };
        var plan = await _center.ScheduleAsync("A.fail", new TaskSchedule.Once(DateTimeOffset.UtcNow, options),
            _ => throw new IOException());
        await plan.Completion.WaitAsync(deadline.Token);
        await entered.Task.WaitAsync(deadline.Token);
        begin.SetResult();
        var result = await worker.Completion.WaitAsync(deadline.Token);
        var error = await callback.Task.WaitAsync(deadline.Token);
        if (stopFirst) {
            Assert.IsType<InvalidOperationException>(error);
            Assert.Equal(ScheduledTaskState.Succeeded, result.State);
            Assert.True(_center.StartModule("A"));
        } else {
            Assert.Null(error);
            Assert.IsType<InvalidOperationException>(result.LastError);
            Assert.False(_center.StartModule("A"));
        }
    }

    /// <summary>同一业务分组汇总两个模块的通知，单独停止模块时仅等待自己的通知。两个模块还可以复用相同的业务 ID 后缀。</summary>
    [Fact]
    public async Task SharedNotificationGroupTracksBothModulesAndDrainsIndependently() {
        var group = new ScheduledNotificationGroup();
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task Fail(string id, Task release) {
            var options = new OnceWorkOptions {
                NotificationGroup = group,
                OnFailureAsync = async (_, token) => await release.WaitAsync(token)
            };
            var plan = await _center.ScheduleAsync(id, new TaskSchedule.Once(DateTimeOffset.UtcNow, options),
                _ => throw new IOException());
            var result = await plan.Completion.WaitAsync(Limit);
            Assert.Same(group, ((TaskSchedule.Once)result.Schedule).Options!.NotificationGroup);
        }
        try {
            await Fail("A.fail", first.Task);
            await Fail("B.fail", second.Task);
            var drained = group.Drained;
            var stopA = _center.StopModuleAsync("A");
            var stopB = _center.StopModuleAsync("B");
            Assert.False(drained.IsCompleted);
            Assert.False(stopA.IsCompleted);
            first.SetResult();
            await stopA.WaitAsync(Limit);
            Assert.False(stopB.IsCompleted);
            Assert.False(drained.IsCompleted);
            second.SetResult();
            await Task.WhenAll(drained, stopB).WaitAsync(Limit);
            Assert.True(group.Drained.IsCompletedSuccessfully);
        } finally {
            first.TrySetResult();
            second.TrySetResult();
        }
    }

    /// <summary>业务自行处理单轮到期并正常返回时，所有执行器都应写入成功时间。整条计划取消仍按取消处理。</summary>
    [Fact]
    public async Task HandledDeadlineRecordsSuccessWithoutHidingPlanCancellation() {
        var timeout = TimeSpan.FromMilliseconds(60);
        async Task HandleDeadline(CancellationToken token) {
            try { await Task.Delay(Timeout.InfiniteTimeSpan, token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        }
        foreach (var rule in new TaskSchedule[] {
            new TaskSchedule.Background { RunTimeout = timeout },
            new TaskSchedule.Once(DateTimeOffset.UtcNow, new OnceWorkOptions { RunTimeout = timeout }),
            new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1) { RunTimeout = timeout }
        }) {
            var plan = await _center.ScheduleAsync("deadline", rule, HandleDeadline);
            var result = await plan.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Succeeded, result.State);
            Assert.NotNull(result.LastSucceededAt);
            Assert.Equal(result.LastFinishedAt, result.LastSucceededAt);
            Assert.Null(result.LastFailedAt);
            Assert.Equal(0, result.FailureCount);
        }

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var once = await _center.ScheduleAsync("cancel", new TaskSchedule.Once(DateTimeOffset.UtcNow) {
            RunTimeout = TimeSpan.FromMinutes(1)
        }, async token => {
            started.SetResult();
            await HandleDeadline(token);
        });
        await started.Task.WaitAsync(Limit);
        Assert.True(once.Cancel());
        var cancelled = await once.Completion.WaitAsync(Limit);
        Assert.Equal(ScheduledTaskState.Cancelled, cancelled.State);
        Assert.Null(cancelled.LastSucceededAt);
        Assert.Null(cancelled.LastFailedAt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NotificationDrainIncludesQueuedWorkAndCanBeDisabled(bool drain) {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration["TaskManagement:DrainNotificationsOnModuleStop"] = drain.ToString();
        builder.Services.AddQuartz(q => q.ConfigureScheduler(o => o.InstanceName = "drain-test"));
        builder.Services.AddScheduledTimeWork(1, 1).AddTaskManagementCenter();
        var host = builder.Build();
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ran = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            async Task Fail(string id, Func<OnceWorkFailure, CancellationToken, ValueTask> notify) {
                var item = await center.ScheduleAsync(id, new TaskSchedule.Once(DateTimeOffset.UtcNow,
                    new OnceWorkOptions { OnFailureAsync = notify }), _ => throw new IOException());
                await item.Completion.WaitAsync(Limit);
            }
            await Fail("Other.busy", async (_, token) => {
                started.SetResult();
                await release.Task.WaitAsync(token);
            });
            await started.Task.WaitAsync(Limit);
            await Fail("PLC.queued", (_, _) => { ran.TrySetResult(); return ValueTask.CompletedTask; });
            var stopping = center.StopModuleAsync("PLC");
            if (drain) {
                Assert.False(stopping.IsCompleted);
                Assert.Throws<InvalidOperationException>(() => center.StartModule("PLC"));
            } else {
                Assert.Empty(await stopping.WaitAsync(Limit));
                Assert.True(center.StartModule("PLC"));
            }
            Assert.False(ran.Task.IsCompleted);
            release.SetResult();
            await ran.Task.WaitAsync(Limit);
            Assert.Empty(await stopping.WaitAsync(Limit));
            if (drain) Assert.True(center.StartModule("PLC"));
        } finally {
            release.TrySetResult();
            await host.StopAsync(Limit);
        }
    }

    [Fact]
    public async Task BatchWaitIsVisibleToLaterWaitersUntilDrainCompletes() {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finished = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var a = await _center.ScheduleAsync("A.running", new TaskSchedule.Once(DateTimeOffset.UtcNow), async token => {
            ready.SetResult();
            await start.Task.WaitAsync(Limit);
            var error = await Record.ExceptionAsync(() => _center.Find("B.running")!.WaitAsync().WaitAsync(TimeSpan.FromSeconds(2)));
            finished.TrySetResult(error);
            token.ThrowIfCancellationRequested();
        });
        await ready.Task.WaitAsync(Limit);
        var b = await _center.ScheduleAsync("B.running", new TaskSchedule.Background(), async token => {
            var stopping = _center.StopModuleAsync("A", token);
            start.SetResult();
            await stopping.WaitAsync(Limit);
        });
        Assert.IsType<InvalidOperationException>(await finished.Task.WaitAsync(Limit));
        Assert.Equal(ScheduledTaskState.Cancelled, (await a.Completion.WaitAsync(Limit)).State);
        Assert.Equal(ScheduledTaskState.Succeeded, (await b.Completion.WaitAsync(Limit)).State);
    }

    [Fact]
    public async Task AlreadyDispatchedRoundDoesNotUndoAnActualQuartzPause() {
        var scheduler = await _host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
        var gate = new HoldDispatch();
        scheduler.ListenerManager.AddTriggerListener(gate);
        var ran = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var plan = await _center.ScheduleAsync("busy", new TaskSchedule.Interval(TimeSpan.FromSeconds(1)), _ => {
            ran.TrySetResult();
            return Task.CompletedTask;
        });
        try {
            await gate.Entered.Task.WaitAsync(Limit);
            Assert.True(await plan.PauseAsync());
        } finally { gate.Release.TrySetResult(); }
        await ran.Task.WaitAsync(Limit);
        using var timeout = new CancellationTokenSource(Limit);
        while (plan.Snapshot.LastFinishedAt is null) await Task.Delay(10, timeout.Token);
        Assert.Equal(ScheduledTaskState.Paused, plan.Snapshot.State);
        Assert.Null(plan.Snapshot.NextRunTime);
        Assert.True(await plan.ResumeAsync());
    }

    [Fact]
    public async Task SuccessFailureAndDurationMetricsSurviveAcrossRounds() {
        var first = new TaskCompletionSource<TaskSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var plan = await _center.ScheduleAsync("metrics", new TaskSchedule.Interval(TimeSpan.FromMilliseconds(100), Count: 2),
            async token => {
                if (++calls == 1) {
                    await Task.Delay(20, token);
                    return;
                }
                first.SetResult(_center.Find("metrics")!.Snapshot);
                throw new IOException("offline");
            });
        var result = await plan.Completion.WaitAsync(Limit);
        var previous = await first.Task.WaitAsync(Limit);
        Assert.NotNull(previous.LastSucceededAt);
        Assert.Null(previous.LastFailedAt);
        Assert.Equal(previous.LastFinishedAt, result.LastSucceededAt);
        Assert.Equal(result.LastFinishedAt, result.LastFailedAt);
        var firstTicks = previous.LastDuration!.Value.Ticks;
        var lastTicks = result.LastDuration!.Value.Ticks;
        Assert.Equal((firstTicks + lastTicks) / 2, result.AverageDuration!.Value.Ticks);
        Assert.Equal(Math.Max(firstTicks, lastTicks), result.MaxDuration!.Value.Ticks);

        var skip = await _center.ScheduleAsync("metrics", new TaskSchedule.Once(DateTimeOffset.UtcNow.AddMinutes(-1),
            new OnceWorkOptions(TimeSpan.Zero)), _ => Task.CompletedTask);
        var skipped = await skip.Completion.WaitAsync(Limit);
        Assert.Equal(1, skipped.SkippedCount);
        Assert.Null(skipped.AverageDuration);
        Assert.Null(skipped.LastSucceededAt);
        Assert.Null(skipped.LastFailedAt);
    }

    [Fact]
    public async Task NotificationCannotDrainItselfOrCloseItsModule() {
        var checkedStop = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var options = new OnceWorkOptions(TimeSpan.Zero) {
            OnSkippedAsync = async (_, token) => {
                var error = await Record.ExceptionAsync(() => _center.StopModuleAsync("N", token).WaitAsync(TimeSpan.FromSeconds(2)));
                checkedStop.SetResult(error);
            }
        };
        var plan = await _center.ScheduleAsync("N.skip", new TaskSchedule.Once(DateTimeOffset.UtcNow.AddDays(-1), options),
            _ => Task.CompletedTask);
        Assert.IsType<InvalidOperationException>(await checkedStop.Task.WaitAsync(Limit));
        Assert.False(_center.StartModule("N"));
        Assert.Equal(1, (await plan.Completion.WaitAsync(Limit)).SkippedCount);
        Assert.Empty(await _center.StopModuleAsync("N").WaitAsync(Limit));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WaitingForQueuedWorkInSamePoolFailsBeforeExhaustion(bool quartz) {
        var later = DateTimeOffset.UtcNow.AddHours(1);
        TaskSchedule Rule(DateTimeOffset at) => quartz
            ? new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1, at)
            : new TaskSchedule.Once(at);
        var child = await _center.ScheduleAsync("pool.child", Rule(later), _ => Task.CompletedTask);
        var waiters = await Task.WhenAll(Enumerable.Range(0, 4).Select(i =>
            _center.ScheduleAsync($"pool.{i}", Rule(DateTimeOffset.UtcNow), async token => {
                await child.WaitAsync(token).WaitAsync(TimeSpan.FromSeconds(2));
            })));
        var results = await Task.WhenAll(waiters.Select(item => item.Completion)).WaitAsync(Limit);
        Assert.All(results, item => Assert.IsType<InvalidOperationException>(item.LastError));
        Assert.Equal(ScheduledTaskState.Waiting, child.Snapshot.State);
        var next = await _center.ScheduleAsync("pool.next", Rule(DateTimeOffset.UtcNow), _ => Task.CompletedTask);
        Assert.Equal(ScheduledTaskState.Succeeded, (await next.Completion.WaitAsync(Limit)).State);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ModuleBatchRejectsCycleBeforeCancellingAnyHandle(bool close) {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = await _center.ScheduleAsync("A.pending", new TaskSchedule.Once(DateTimeOffset.UtcNow.AddDays(1)),
            _ => Task.CompletedTask);
        var b = await _center.ScheduleAsync("B.worker", new TaskSchedule.Background(), async token => {
            await entered.Task.WaitAsync(token);
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            if (close) await _center.StopModuleAsync("A", deadline.Token);
            else await _center.CancelModuleAsync("A", deadline.Token);
        });
        var a = await _center.ScheduleAsync("A.worker", new TaskSchedule.Once(DateTimeOffset.UtcNow), async _ => {
            var wait = b.WaitAsync();
            entered.SetResult();
            await wait.WaitAsync(Limit);
        });
        Assert.IsType<InvalidOperationException>((await b.Completion.WaitAsync(Limit)).LastError);
        Assert.Equal(ScheduledTaskState.Succeeded, (await a.Completion.WaitAsync(Limit)).State);
        Assert.Equal(ScheduledTaskState.Waiting, pending.Snapshot.State);
        Assert.False(_center.StartModule("A"));
    }

    [Fact]
    public async Task QuartzCommandsCheckExternalStateAndDispatchCorrectsCachedPause() {
        var scheduler = await _host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
        var triggered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var plan = await _center.ScheduleAsync("device", new TaskSchedule.Interval(TimeSpan.FromMilliseconds(150),
            StartAt: DateTimeOffset.UtcNow.AddMilliseconds(800)), _ => {
            triggered.TrySetResult();
            return Task.CompletedTask;
        });
        var key = new TriggerKey(plan.Snapshot.RegistrationId!, "Scaffold.TaskManagementCenter");
        Assert.True(await plan.PauseAsync());
        await scheduler.ResumeTrigger(key);
        Assert.True(await plan.PauseAsync());
        Assert.Equal(TriggerState.Paused, await scheduler.GetTriggerState(key));
        Assert.False(await plan.PauseAsync());
        await scheduler.ResumeTrigger(key);
        await triggered.Task.WaitAsync(Limit);
        await Task.Delay(50);
        Assert.NotEqual(ScheduledTaskState.Paused, plan.Snapshot.State);
        await scheduler.PauseTrigger(key);
        Assert.True(await plan.ResumeAsync());
        Assert.True(await plan.PauseAsync());
        await Task.Delay(200);
        var count = plan.Snapshot.RunCount;
        await Task.Delay(400);
        Assert.Equal(count, plan.Snapshot.RunCount);
        Assert.Equal(ScheduledTaskState.Paused, plan.Snapshot.State);
    }

    [Fact]
    public async Task ModuleStopWaitsForNotificationsEvenAfterPlanHasLeftActiveTable() {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var options = new OnceWorkOptions {
            OnFailureAsync = async (_, token) => {
                entered.TrySetResult();
                await release.Task.WaitAsync(token);
            }
        };
        try {
            var plan = await _center.ScheduleAsync("PLC.notify", new TaskSchedule.Once(DateTimeOffset.UtcNow, options),
                _ => throw new IOException());
            await plan.Completion.WaitAsync(Limit);
            await entered.Task.WaitAsync(Limit);
            Assert.Null(_center.Find("PLC.notify"));
            using var token = new CancellationTokenSource();
            var stopping = _center.StopModuleAsync("PLC", token.Token);
            Assert.False(stopping.IsCompleted);
            token.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stopping);
            Assert.Throws<InvalidOperationException>(() => _center.StartModule("PLC"));
            var retry = _center.StopModuleAsync("PLC");
            Assert.False(retry.IsCompleted);
            release.SetResult();
            Assert.Empty(await retry.WaitAsync(Limit));
            Assert.True(_center.StartModule("PLC"));
        } finally { release.TrySetResult(); }
    }

    [Fact]
    public async Task TimeoutLimitsAreIdenticalForDirectQueueAndAllCenterOptions() {
        var queue = _host.Services.GetRequiredService<IScheduledTimeWork>();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var later = DateTimeOffset.UtcNow.AddDays(1);
        foreach (var timeout in new[] { TimeSpan.FromTicks(1), TimeSpan.FromMilliseconds(uint.MaxValue - 1).Add(TimeSpan.FromTicks(1)) }) {
            var once = new OnceWorkOptions { RunTimeout = timeout };
            var daily = new DailyWorkOptions { RunTimeout = timeout };
            Task Work(CancellationToken _) => Task.CompletedTask;
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => queue.ScheduleOnceAsync(later, Work, stop.Token, once));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => queue.ScheduleDailyAsync(default, Work, stop.Token, daily));
            foreach (var rule in new TaskSchedule[] { new TaskSchedule.Once(later, once), new TaskSchedule.Daily(default, daily),
                         new TaskSchedule.Once(later) { RunTimeout = timeout } })
                await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _center.ScheduleAsync("limit", rule, Work));
        }
    }
}
