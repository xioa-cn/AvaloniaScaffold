using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quartz;
using Scaffold.DependencyInjection.Background;
using Scaffold.TaskManagementCenter;

namespace ScaffoldCommon.Test;

public sealed partial class TaskManagementCenterTest {
    /// <summary>主动过期立即退出设备队列，释放等待节点并发送一次跳过通知，Daily 应继续安排下一天。</summary>
    /// <param name="daily">分别验证一次计划的终态和每日计划的重新排期。</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExpiredDeviceWaitLeavesQueueBeforeOwnerReturns(bool daily) {
        var owner = await _center.ScheduleAsync("owner", new TaskSchedule.Background { MutexKey = "PLC" },
            token => Task.Delay(Timeout.Infinite, token));
        await AwaitSnapshotAsync(owner, s => s.State == ScheduledTaskState.Running);
        var notices = 0;
        var tolerance = TimeSpan.FromMilliseconds(400);
        var at = DateTimeOffset.UtcNow.AddMilliseconds(400);
        TaskSchedule rule = daily
            ? new TaskSchedule.Daily(TimeOnly.FromDateTime(at.UtcDateTime), new DailyWorkOptions {
                TimeZone = TimeZoneInfo.Utc, MaxLateness = tolerance, ExpireWhileWaiting = true,
                OnSkipped = _ => Interlocked.Increment(ref notices)
            })
            : new TaskSchedule.Once(at, new OnceWorkOptions(tolerance) {
                ExpireWhileWaiting = true, OnSkipped = _ => Interlocked.Increment(ref notices)
            });
        var plan = await _center.ScheduleAsync("P.read", rule with {
            MutexKey = "PLC", MutexTimeout = TimeSpan.FromSeconds(30)
        }, _ => throw new InvalidOperationException("过期任务不应进入业务"));
        try {
            await AwaitSnapshotAsync(plan, s => s.IsWaitingForMutex);
            if (daily) await AwaitSnapshotAsync(plan, s => s.SkippedCount == 1 && s.NextRunTime > at.AddHours(23));
            else Assert.Equal(ScheduledTaskState.Skipped, (await plan.Completion.WaitAsync(Limit)).State);
            Assert.Equal(1, plan.Snapshot.SkippedCount);
            Assert.Equal(0, plan.Snapshot.RunCount);
            Assert.Equal(0, plan.Snapshot.FailureCount);
            Assert.False(plan.Snapshot.IsWaitingForMutex);
            Assert.Empty(Assert.Single(_center.GetDevices()).Waiters);
            await _center.StopModuleAsync("P").WaitAsync(Limit);
            Assert.Equal(1, Volatile.Read(ref notices));
        } finally { owner.Cancel(); }
    }

    /// <summary>设备视图按真实申请顺序复制，取消不修改旧视图，交接后能分别查看等待和调度延迟。</summary>
    [Fact]
    public async Task DeviceViewAndWaitDurationFollowFifoHandoff() {
        var owner = await _center.ScheduleAsync("owner", new TaskSchedule.Once(DateTimeOffset.UtcNow) { MutexKey = "A" },
            token => Task.Delay(Timeout.Infinite, token));
        await AwaitSnapshotAsync(owner, s => s.State == ScheduledTaskState.Running);
        var first = await _center.ScheduleAsync("first", new TaskSchedule.Background { MutexKey = "A" }, _ => Task.CompletedTask);
        await AwaitSnapshotAsync(first, s => s.IsWaitingForMutex);
        var second = await _center.ScheduleAsync("second", new TaskSchedule.Once(DateTimeOffset.UtcNow) {
            MutexKey = "A"
        }, _ => Task.CompletedTask);
        await AwaitSnapshotAsync(second, s => s.IsWaitingForMutex);
        var view = Assert.Single(_center.GetDevices());
        Assert.Equal("owner", view.OwnerId);
        Assert.Equal(owner.Snapshot.RegistrationId, view.OwnerRegistrationId);
        Assert.Equal(["first", "second"], view.Waiters.Select(w => w.Id));
        Assert.True(view.HeldDuration >= view.Waiters[0].WaitDuration);
        first.Cancel();
        await first.Completion.WaitAsync(Limit);
        Assert.Equal("second", Assert.Single(Assert.Single(_center.GetDevices()).Waiters).Id);
        Assert.Equal(2, view.Waiters.Count);
        owner.Cancel();
        var result = await second.Completion.WaitAsync(Limit);
        Assert.True(result.LastMutexWait > TimeSpan.Zero);
        Assert.True(result.LastStartDelay > TimeSpan.Zero);
        Assert.Empty(_center.GetDevices());
        Assert.Empty(_center.GetRunHistory());
    }

    /// <summary>跨模块通信失败达到阈值后，已有等待者和新请求都不得执行。冷却后一次成功清零，逐轮历史有界。</summary>
    [Fact]
    public async Task DeviceCircuitProtectsQueuedWorkAndHistoryKeepsOnlyRealRounds() {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration["TaskManagement:DeviceFailureThreshold"] = "2";
        builder.Configuration["TaskManagement:DeviceCooldown"] = "00:00:01";
        builder.Configuration["TaskManagement:RunHistoryCapacity"] = "2";
        builder.Services.AddQuartz(q => q.ConfigureScheduler(o => o.InstanceName = "device-recovery"));
        builder.Services.AddTaskManagementCenter();
        var host = builder.Build();
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var rule = new TaskSchedule.Background { MutexKey = "port", Retry = new TaskRetryPolicy(1, TimeSpan.FromMilliseconds(5)) };
            var one = await center.ScheduleAsync("A.read", rule, _ => throw new IOException());
            Assert.Equal(1, (await one.Completion.WaitAsync(Limit)).RetryCount);
            Assert.Equal(1, Assert.Single(center.GetDevices()).ConsecutiveFailures);
            Assert.Equal(1, Assert.Single(center.GetRunHistory()).Retries);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var two = await center.ScheduleAsync("B.read", rule with { Retry = null }, async t => {
                await release.Task.WaitAsync(t);
                throw new TimeoutException();
            });
            await AwaitSnapshotAsync(two, s => s.State == ScheduledTaskState.Running);
            var queued = await center.ScheduleAsync("C.read", new TaskSchedule.Once(DateTimeOffset.UtcNow) {
                MutexKey = "port"
            }, _ => throw new InvalidOperationException("不得进入业务"));
            await AwaitSnapshotAsync(queued, s => s.IsWaitingForMutex);
            release.SetResult();
            await two.Completion.WaitAsync(Limit);
            Assert.Equal(1, (await queued.Completion.WaitAsync(Limit)).DispatchFailureCount);
            var device = Assert.Single(center.GetDevices());
            Assert.NotNull(device.BlockedUntil);
            var blocked = await center.ScheduleAsync("A.read", rule, _ => Task.CompletedTask);
            Assert.Equal(0, (await blocked.Completion.WaitAsync(Limit)).RunCount);
            Assert.Equal(["B.read", "A.read"], center.GetRunHistory().Select(r => r.Id));
            var free = await center.ScheduleAsync("D.read", rule with { MutexKey = "other" }, _ => Task.CompletedTask);
            Assert.Equal(ScheduledTaskState.Succeeded, (await free.Completion.WaitAsync(Limit)).State);
            await Task.Delay(TimeSpan.FromMilliseconds(1100));
            var recovered = await center.ScheduleAsync("A.read", rule, _ => Task.CompletedTask);
            Assert.Equal(ScheduledTaskState.Succeeded, (await recovered.Completion.WaitAsync(Limit)).State);
            Assert.Empty(center.GetDevices());
            var history = center.GetRunHistory();
            Assert.Equal(["A.read", "D.read"], history.Select(r => r.Id));
            Assert.Equal(recovered.Snapshot.RegistrationId, history[0].RegistrationId);
            Assert.NotEqual(one.Snapshot.RegistrationId, history[0].RegistrationId);
            Assert.Empty(center.GetHistory());
        } finally { await host.StopAsync(Limit); }
    }

    /// <summary>停机信号已发出后，忽略取消的通知退出前 Host 不能返回，即使计划没有模块名。</summary>
    [Fact]
    public async Task HostShutdownDrainsActualCallbacksWithoutModuleName() {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var group = new ScheduledNotificationGroup();
        var plan = await _center.ScheduleAsync("notify", new TaskSchedule.Once(DateTimeOffset.UtcNow, new OnceWorkOptions {
            NotificationGroup = group,
            OnFailureAsync = async (_, token) => {
                using var registration = token.Register(() => cancelled.TrySetResult());
                started.SetResult();
                await release.Task;
            }
        }), _ => throw new IOException());
        await plan.Completion.WaitAsync(Limit);
        await started.Task.WaitAsync(Limit);
        var stopping = _host.StopAsync(Limit);
        try {
            await cancelled.Task.WaitAsync(Limit);
            await Task.Delay(100);
            Assert.False(stopping.IsCompleted);
        } finally { release.TrySetResult(); }
        await stopping.WaitAsync(Limit);
        Assert.True(group.Drained.IsCompleted);
    }

    /// <summary>后台 A 等定点 C，设备前面还排着后台 B。交接给 B 前就应拒绝这条等待链。</summary>
    [Fact]
    public async Task DevicePredecessorCannotBeBlockedByTheWaitingWorker() {
        var owner = await _center.ScheduleAsync("hold", new TaskSchedule.Once(DateTimeOffset.UtcNow) { MutexKey = "port" },
            token => Task.Delay(Timeout.Infinite, token));
        await AwaitSnapshotAsync(owner, item => item.State == ScheduledTaskState.Running);
        var b = await _center.ScheduleAsync("B", new TaskSchedule.Background { MutexKey = "port" }, _ => Task.CompletedTask);
        await AwaitSnapshotAsync(b, item => item.IsWaitingForMutex);
        var c = await _center.ScheduleAsync("C", new TaskSchedule.Once(DateTimeOffset.UtcNow) { MutexKey = "port" },
            _ => Task.CompletedTask);
        await AwaitSnapshotAsync(c, item => item.IsWaitingForMutex);
        var a = await _center.ScheduleAsync("A", new TaskSchedule.Background(), token => c.WaitAsync(token));
        try {
            Assert.IsType<InvalidOperationException>((await a.Completion.WaitAsync(Limit)).LastError);
        } finally {
            owner.Cancel();
            a.Cancel();
        }
        Assert.Equal(ScheduledTaskState.Succeeded, (await b.Completion.WaitAsync(Limit)).State);
        Assert.Equal(ScheduledTaskState.Succeeded, (await c.Completion.WaitAsync(Limit)).State);
    }

    /// <summary>共享 Quartz 直接暂停时，即使巡检还没来得及同步，设备交接也不能启动通信。</summary>
    [Fact]
    public async Task ExternalPauseIsCheckedAtDeviceHandoff() {
        var owner = await _center.ScheduleAsync("owner", new TaskSchedule.Background { MutexKey = "port" },
            token => Task.Delay(Timeout.Infinite, token));
        await AwaitSnapshotAsync(owner, item => item.State == ScheduledTaskState.Running);
        var plan = await _center.ScheduleAsync("poll", new TaskSchedule.Interval(TimeSpan.FromHours(1), 2) {
            MutexKey = "port"
        }, _ => throw new InvalidOperationException("暂停时不能进入设备业务"));
        await AwaitSnapshotAsync(plan, item => item.IsWaitingForMutex);
        var scheduler = await _host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
        await scheduler.PauseTrigger(new TriggerKey(plan.Snapshot.RegistrationId!, "Scaffold.TaskManagementCenter"));
        owner.Cancel();
        await AwaitSnapshotAsync(plan, item => item.SkippedCount == 1 || item.RunCount > 0);
        Assert.Equal(ScheduledTaskState.Paused, plan.Snapshot.State);
        Assert.Equal(0, plan.Snapshot.RunCount);
        Assert.True(await plan.ResumeAsync());
        plan.Cancel();
        await plan.Completion.WaitAsync(Limit);
    }

    /// <summary>模拟业务成功后释放依赖失败的作用域。即使异常类型可重试，也不能再次下发设备指令。</summary>
    private sealed class ScopeProbe : IJob, IAsyncDisposable {
        /// <summary>测试实例在根容器里共享的业务调用记录。</summary>
        internal readonly List<string> Calls;

        /// <summary>本次释放是否模拟设备连接关闭异常。</summary>
        private readonly bool _fail;

        /// <summary>构造一次独立尝试。</summary>
        /// <param name="calls">记录本次执行及释放顺序。</param>
        /// <param name="fail">为 true 时在释放阶段抛出通信异常。</param>
        internal ScopeProbe(List<string> calls, bool fail) => (Calls, _fail) = (calls, fail);

        /// <inheritdoc/>
        public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) {
            Calls.Add("execute");
            if (context.JobDetail.Key.Name == "both") throw new InvalidOperationException("业务故障");
            if (context.JobDetail.Key.Name == "retry" && Calls.Count == 1) throw new IOException("读取超时");
            return ValueTask.CompletedTask;
        }

        /// <inheritdoc/>
        public ValueTask DisposeAsync() {
            Calls.Add("dispose");
            if (_fail) throw new IOException("释放失败");
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>作用域错误不能触发重试；业务和释放同时失败时保留两个原因。</summary>
    /// <param name="mode">注入解析故障、释放故障、双重故障或可正常重试的业务故障。</param>
    [Theory]
    [InlineData("resolve")]
    [InlineData("dispose")]
    [InlineData("both")]
    [InlineData("retry")]
    public async Task OnlyExecutionErrorsMayRetryScopedJobs(string mode) {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        var calls = new List<string>();
        var scopes = 0;
        builder.Services.AddScoped(_ => {
            scopes++;
            if (mode == "resolve") throw new IOException("解析失败");
            return new ScopeProbe(calls, mode is "dispose" or "both");
        });
        builder.Services.AddQuartz(q => q.ConfigureScheduler(o => o.InstanceName = "scope-probe"));
        builder.Services.AddTaskManagementCenter();
        var host = builder.Build();
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var handle = await center.ScheduleAsync<ScopeProbe>(mode, new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1) {
                Retry = new TaskRetryPolicy(2, TimeSpan.FromMilliseconds(10))
            });
            var result = await handle.Completion.WaitAsync(Limit);
            if (mode == "retry") {
                Assert.Equal(ScheduledTaskState.Succeeded, result.State);
                Assert.Equal(1, result.RetryCount);
                Assert.Null(result.ScopeError);
                Assert.Equal(["execute", "dispose", "execute", "dispose"], calls);
                return;
            }
            Assert.Equal(1, scopes);
            Assert.Equal(ScheduledTaskState.Failed, result.State);
            Assert.Equal(0, result.RetryCount);
            Assert.Equal(1, result.FailureCount);
            Assert.IsType<IOException>(result.ScopeError);
            if (mode == "resolve") Assert.Empty(calls);
            else Assert.Equal(["execute", "dispose"], calls);
            if (mode == "both") Assert.Equal("业务故障", result.LastError?.Message);
            else Assert.Same(result.ScopeError, result.LastError);
        } finally { await host.StopAsync(Limit); }
    }

    /// <summary>四个定点工作等待同一台设备时，空闲设备仍能运行。原设备释放后过期项走正常跳过和通知路径。</summary>
    [Fact]
    public async Task BusyDeviceReleasesScheduledSlotsAndRechecksLateness() {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = await _center.ScheduleAsync("owner", new TaskSchedule.Background { MutexKey = "PLC1" }, async t => {
            entered.SetResult();
            await release.Task.WaitAsync(t);
        });
        await entered.Task.WaitAsync(Limit);
        var notices = 0;
        var options = new OnceWorkOptions(TimeSpan.FromMilliseconds(600)) {
            OnSkipped = _ => Interlocked.Increment(ref notices)
        };
        try {
            var waiting = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => _center.ScheduleAsync($"P.read{i}",
                new TaskSchedule.Once(DateTimeOffset.UtcNow, options) { MutexKey = "PLC1" },
                _ => throw new InvalidOperationException("过期业务被调用"))));
            foreach (var handle in waiting) await AwaitSnapshotAsync(handle, s => s.IsWaitingForMutex);
            var other = await _center.ScheduleAsync("Q.read", new TaskSchedule.Once(DateTimeOffset.UtcNow) {
                MutexKey = "PLC2"
            }, _ => Task.CompletedTask);
            Assert.Equal(ScheduledTaskState.Succeeded, (await other.Completion.WaitAsync(Limit)).State);
            await Task.Delay(700);
            release.SetResult();
            var results = await Task.WhenAll(waiting.Select(item => item.Completion)).WaitAsync(Limit);
            Assert.All(results, s => {
                Assert.Equal(ScheduledTaskState.Skipped, s.State);
                Assert.Equal(0, s.RunCount);
                Assert.Equal(1, s.SkippedCount);
                Assert.False(s.IsWaitingForMutex);
            });
            await _center.StopModuleAsync("P").WaitAsync(Limit);
            Assert.Equal(4, Volatile.Read(ref notices));
        } finally {
            release.TrySetResult();
            await owner.Completion.WaitAsync(Limit);
        }
    }

    /// <summary>后台消费者跳过等待设备的项。取消队中节点后仍按原申请顺序执行，保持后台业务串行。</summary>
    [Fact]
    public async Task BackgroundAdmissionIsFifoAndRemovesCancelledWaiter() {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = await _center.ScheduleAsync("owner", new TaskSchedule.Once(DateTimeOffset.UtcNow) {
            MutexKey = "port"
        }, async token => { entered.SetResult(); await release.Task.WaitAsync(token); });
        await entered.Task.WaitAsync(Limit);
        var calls = new List<int>();
        var queued = new List<ITaskHandle>();
        try {
            for (var i = 0; i < 6; i++) {
                var index = i;
                var handle = await _center.ScheduleAsync($"wait.{index}", new TaskSchedule.Background { MutexKey = "port" },
                    _ => { calls.Add(index); return Task.CompletedTask; });
                await AwaitSnapshotAsync(handle, s => s.IsWaitingForMutex);
                queued.Add(handle);
            }
            Assert.True(queued[2].Cancel());
            Assert.Equal(ScheduledTaskState.Cancelled, (await queued[2].Completion.WaitAsync(Limit)).State);
            var other = await _center.ScheduleAsync("free", new TaskSchedule.Background(), _ => Task.CompletedTask);
            await other.Completion.WaitAsync(Limit);
            Assert.Empty(calls);
            release.SetResult();
            await Task.WhenAll(queued.Select(h => h.Completion)).WaitAsync(Limit);
            Assert.Equal([0, 1, 3, 4, 5], calls);
        } finally {
            release.TrySetResult();
            await owner.Completion.WaitAsync(Limit);
        }
    }

    /// <summary>设备申请恢复后仍独占后台执行名额。此时普通工作可以取消，无需等占用名额的业务结束。</summary>
    [Fact]
    public async Task ResumedDeviceWorkSharesTheSerialSlotWithOrdinaryWork() {
        var occupied = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = await _center.ScheduleAsync("owner", new TaskSchedule.Once(DateTimeOffset.UtcNow) {
            MutexKey = "port"
        }, token => { occupied.SetResult(); return Task.Delay(Timeout.Infinite, token); });
        await occupied.Task.WaitAsync(Limit);
        var resumed = await _center.ScheduleAsync("reader", new TaskSchedule.Background { MutexKey = "port" },
            token => { running.SetResult(); return Task.Delay(Timeout.Infinite, token); });
        try {
            await AwaitSnapshotAsync(resumed, s => s.IsWaitingForMutex);
            // 确认消费者已放下 reader，避免同步取得设备走到普通工作路径。
            var next = await _center.ScheduleAsync("ready", new TaskSchedule.Background(), _ => Task.CompletedTask);
            await next.Completion.WaitAsync(Limit);
            owner.Cancel();
            await running.Task.WaitAsync(Limit);
            var ordinary = await _center.ScheduleAsync("ordinary", new TaskSchedule.Background(),
                _ => throw new InvalidOperationException("后台任务不得并行执行"));
            await Task.Delay(80);
            Assert.True(ordinary.Cancel());
            var result = await ordinary.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Cancelled, result.State);
            Assert.Equal(0, result.RunCount);
            Assert.Equal(ScheduledTaskState.Running, resumed.Snapshot.State);
        } finally {
            owner.Cancel();
            resumed.Cancel();
            await Task.WhenAll(owner.Completion, resumed.Completion).WaitAsync(Limit);
        }
    }

    /// <summary>进入设备等待后才超过迟到容限，最终申请超时的本轮只报告一次失败，不能再发跳过通知。</summary>
    [Fact]
    public async Task OnceMutexTimeoutTakesPrecedenceOverLateSkip() {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = await _center.ScheduleAsync("owner", new TaskSchedule.Background { MutexKey = "port" },
            token => { entered.SetResult(); return Task.Delay(Timeout.Infinite, token); });
        await entered.Task.WaitAsync(Limit);
        try {
            var failures = 0;
            var skips = 0;
            var options = new OnceWorkOptions(TimeSpan.FromMilliseconds(400)) {
                OnFailure = _ => Interlocked.Increment(ref failures),
                OnSkipped = _ => Interlocked.Increment(ref skips)
            };
            var plan = await _center.ScheduleAsync("Station.read", new TaskSchedule.Once(DateTimeOffset.UtcNow, options) {
                MutexKey = "port", MutexTimeout = TimeSpan.FromMilliseconds(600)
            }, _ => throw new InvalidOperationException("未取得设备时不应执行"));
            var result = await plan.Completion.WaitAsync(Limit);
            await _center.StopModuleAsync("Station").WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Failed, result.State);
            Assert.IsType<TimeoutException>(result.LastError);
            Assert.Equal(0, result.RunCount);
            Assert.Equal(1, result.DispatchFailureCount);
            Assert.Equal(1, result.FailureCount);
            Assert.Equal(0, result.SkippedCount);
            Assert.Equal(1, Volatile.Read(ref failures));
            Assert.Equal(0, Volatile.Read(ref skips));
        } finally {
            owner.Cancel();
            await owner.Completion.WaitAsync(Limit);
        }
    }

    /// <summary>两个 Quartz 执行位置中只允许一个等设备。第二次冲突需要交回原生异常，空闲设备无需排队。</summary>
    [Fact]
    public async Task QuartzMutexBudgetKeepsTheOtherWorkerAvailable() {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration["TaskManagement:MaxQuartzMutexWaiters"] = "1";
        builder.Services.AddScaffoldQuartz(q => {
            q.ConfigureScheduler(o => o.InstanceName = "device-budget");
            q.UseDefaultThreadPool(2);
        });
        var calls = new List<string>();
        builder.Services.AddScoped(_ => new ScopedJob(calls));
        builder.Services.AddTaskManagementCenter();
        var host = builder.Build();
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var scheduler = await host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
            var observer = new ObserveJob();
            scheduler.ListenerManager.AddJobListener(observer);
            var a = await center.ScheduleAsync("hold.A", new TaskSchedule.Background { MutexKey = "A" },
                token => Task.Delay(Timeout.Infinite, token));
            var b = await center.ScheduleAsync("hold.B", new TaskSchedule.Once(DateTimeOffset.UtcNow) { MutexKey = "B" },
                token => Task.Delay(Timeout.Infinite, token));
            await AwaitSnapshotAsync(a, s => s.State == ScheduledTaskState.Running);
            await AwaitSnapshotAsync(b, s => s.State == ScheduledTaskState.Running);
            var rule = new TaskSchedule.Interval(TimeSpan.FromSeconds(1), Count: 1) { MutexKey = "A" };
            var first = await center.ScheduleAsync<ScopedJob>("read.A", rule);
            await AwaitSnapshotAsync(first, s => s.IsWaitingForMutex);
            var second = await center.ScheduleAsync<ScopedJob>("read.B", rule with { MutexKey = "B" });
            var rejected = await second.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Failed, rejected.State);
            Assert.Equal(1, rejected.DispatchFailureCount);
            Assert.Equal(1, rejected.FailureCount);
            Assert.Equal(0, rejected.RunCount);
            Assert.IsType<InvalidOperationException>(rejected.LastError);
            Assert.NotNull(await observer.Seen.Task.WaitAsync(Limit));
            Assert.Empty(calls);
            var other = await center.ScheduleAsync<ScopedJob>("read.C", rule with { MutexKey = "C" });
            Assert.Equal(ScheduledTaskState.Succeeded, (await other.Completion.WaitAsync(Limit)).State);
            Assert.Equal(["read.C", "disposed"], calls);
            Assert.True(first.Snapshot.IsWaitingForMutex);
            first.Cancel();
            await first.Completion.WaitAsync(Limit);
            // 已拒绝的 ID 和取消时归还的等待名额都能立即复用。
            var replacement = await center.ScheduleAsync<ScopedJob>("read.B", rule with { MutexKey = "B" });
            await AwaitSnapshotAsync(replacement, s => s.IsWaitingForMutex);
            b.Cancel();
            Assert.Equal(ScheduledTaskState.Succeeded, (await replacement.Completion.WaitAsync(Limit)).State);
            Assert.Equal(["read.C", "disposed", "read.B", "disposed"], calls);
        } finally { await host.StopAsync(Limit); }
    }

    /// <summary>零等待名额时仅拒绝真正冲突的 Quartz 轮次。定点任务仍可等待，忙碌轮次不能触发业务重试。</summary>
    [Fact]
    public async Task QuartzMutexBudgetZeroStillAllowsFreeDevicesAndScheduledWaits() {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddScaffoldQuartz(q => {
            q.ConfigureScheduler(o => o.InstanceName = "no-device-waits");
            q.UseDefaultThreadPool(1);
        });
        builder.Services.AddTaskManagementCenter();
        builder.Services.Configure<TaskManagementOptions>(options => options.MaxQuartzMutexWaiters = 0);
        var host = builder.Build();
        await using var dispose = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var owner = await center.ScheduleAsync("owner", new TaskSchedule.Background { MutexKey = "A" },
                token => Task.Delay(Timeout.Infinite, token));
            await AwaitSnapshotAsync(owner, s => s.State == ScheduledTaskState.Running);
            var queued = await center.ScheduleAsync("queued", new TaskSchedule.Once(DateTimeOffset.UtcNow) { MutexKey = "A" },
                _ => Task.CompletedTask);
            await AwaitSnapshotAsync(queued, s => s.IsWaitingForMutex);
            var poll = await center.ScheduleAsync("poll", new TaskSchedule.Interval(TimeSpan.FromMilliseconds(100)) {
                MutexKey = "A", MutexTimeout = TimeSpan.FromMinutes(1), MaxConsecutiveFailures = 2,
                Retry = new TaskRetryPolicy(2, TimeSpan.FromMilliseconds(10))
            }, _ => throw new InvalidOperationException("设备忙时不能执行"));
            var result = await poll.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Failed, result.State);
            Assert.Equal(2, result.DispatchFailureCount);
            Assert.Equal(2, result.ConsecutiveFailures);
            Assert.Equal(2, result.FailureCount);
            Assert.Equal(0, result.RetryCount);
            Assert.Equal(0, result.RunCount);
            Assert.Null(result.LastFailedAt);
            Assert.True(queued.Snapshot.IsWaitingForMutex);
            owner.Cancel();
            Assert.Equal(ScheduledTaskState.Succeeded, (await queued.Completion.WaitAsync(Limit)).State);
            var free = await center.ScheduleAsync("poll", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1) {
                MutexKey = "A"
            }, _ => Task.CompletedTask);
            Assert.Equal(ScheduledTaskState.Succeeded, (await free.Completion.WaitAsync(Limit)).State);
        } finally { await host.StopAsync(Limit); }
    }

    /// <summary>等待设备超时不进入业务，不触发业务重试，并遵守连续失败上限。</summary>
    [Fact]
    public async Task MutexTimeoutCountsAsDispatchFailureAndStopsQuartz() {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = await _center.ScheduleAsync("owner", new TaskSchedule.Background { MutexKey = "port" },
            token => { entered.SetResult(); return Task.Delay(Timeout.Infinite, token); });
        await entered.Task.WaitAsync(Limit);
        try {
            var plan = await _center.ScheduleAsync("poll", new TaskSchedule.Interval(TimeSpan.FromMilliseconds(300)) {
                MutexKey = "port", MutexTimeout = TimeSpan.FromMilliseconds(70), MaxConsecutiveFailures = 2,
                Retry = new TaskRetryPolicy(2, TimeSpan.FromMilliseconds(10))
            }, _ => throw new InvalidOperationException("业务不应执行"));
            await AwaitSnapshotAsync(plan, s => s.DispatchFailureCount >= 1);
            Assert.Equal(1, _center.GetOverview().WithFailures);
            var result = await plan.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Failed, result.State);
            Assert.IsType<TimeoutException>(result.LastError);
            Assert.Equal(0, result.RunCount);
            Assert.Equal(0, result.RetryCount);
            Assert.Equal(2, result.DispatchFailureCount);
            Assert.Equal(2, result.FailureCount);
            Assert.Equal(2, result.ConsecutiveFailures);
            Assert.Null(result.LastFailedAt);
        } finally { owner.Cancel(); }
    }

    /// <summary>等待设备时触发的循环保护不能绕过 Quartz 连续失败停止规则。</summary>
    [Fact]
    public async Task QuartzDeviceCycleIsVisibleAndStopsOnFirstRejection() {
        var target = await _center.ScheduleAsync("later", new TaskSchedule.Interval(TimeSpan.FromHours(1),
            StartAt: DateTimeOffset.UtcNow.AddHours(1)), _ => Task.CompletedTask);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = await _center.ScheduleAsync("owner", new TaskSchedule.Background { MutexKey = "port" }, async t => {
            var waiting = target.WaitAsync(t);
            ready.SetResult();
            await waiting;
        });
        try {
            await ready.Task.WaitAsync(Limit);
            var rejected = await _center.ScheduleAsync("poll", new TaskSchedule.Interval(TimeSpan.FromSeconds(1)) {
                MutexKey = "port", MaxConsecutiveFailures = 1
            }, _ => Task.CompletedTask);
            var result = await rejected.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Failed, result.State);
            Assert.IsType<InvalidOperationException>(result.LastError);
            Assert.Equal(0, result.RunCount);
            Assert.Equal(1, result.FailureCount);
            Assert.Equal(1, result.DispatchFailureCount);
            Assert.Equal(1, result.ConsecutiveFailures);
        } finally {
            target.Cancel();
            await owner.Completion.WaitAsync(Limit);
        }
    }

    /// <summary>暂停成功后，仍在设备队列中的 Quartz 轮次不得在设备释放时补执行。</summary>
    [Fact]
    public async Task QuartzPauseWithdrawsThePendingDeviceRequest() {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = await _center.ScheduleAsync("owner", new TaskSchedule.Background { MutexKey = "device" },
            token => { ready.SetResult(); return Task.Delay(Timeout.Infinite, token); });
        await ready.Task.WaitAsync(Limit);
        var calls = 0;
        var plan = await _center.ScheduleAsync("poll", new TaskSchedule.Interval(TimeSpan.FromHours(1), Count: 2) {
            MutexKey = "device"
        }, _ => { Interlocked.Increment(ref calls); return Task.CompletedTask; });
        await AwaitSnapshotAsync(plan, s => s.IsWaitingForMutex);
        Assert.True(await plan.PauseAsync());
        owner.Cancel();
        await owner.Completion.WaitAsync(Limit);
        await AwaitSnapshotAsync(plan, s => s.State == ScheduledTaskState.Paused && s.SkippedCount == 1);
        Assert.False(plan.Snapshot.IsWaitingForMutex);
        Assert.Equal(0, calls);
        Assert.True(await plan.ResumeAsync());
        Assert.True(plan.Cancel());
        await plan.Completion.WaitAsync(Limit);
    }

    /// <summary>等待句柄真实进入指定阶段，不依赖机器执行速度猜测消息先后。</summary>
    /// <param name="handle">本次登记的原始句柄。</param>
    /// <param name="matches">允许继续验证的快照条件。</param>
    private static async Task AwaitSnapshotAsync(ITaskHandle handle, Func<TaskSnapshot, bool> matches) {
        using var stop = new CancellationTokenSource(Limit);
        while (!matches(handle.Snapshot)) {
            Assert.False(handle.Completion.IsCompleted, handle.Snapshot.ToString());
            await Task.Delay(10, stop.Token);
        }
    }

    /// <summary>互斥跨模块和执行器生效。排队期间不消耗业务超时，取消等待不能释放其他任务持有的设备。</summary>
    [Fact]
    public async Task MutexAcrossExecutorsSupportsWaitCancellationAndModuleOverview() {
        const string key = "PLC.Line01";
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = await _center.ScheduleAsync("A.read", new TaskSchedule.Once(DateTimeOffset.UtcNow) { MutexKey = key },
            async token => {
                entered.SetResult();
                await release.Task.WaitAsync(token);
            });
        await entered.Task.WaitAsync(Limit);
        try {
            var next = await _center.ScheduleAsync("B.read", new TaskSchedule.Background {
                MutexKey = key, RunTimeout = TimeSpan.FromMilliseconds(80)
            }, token => {
                token.ThrowIfCancellationRequested();
                Assert.True(release.Task.IsCompleted);
                return Task.CompletedTask;
            });
            var cancelled = await _center.ScheduleAsync("B.stop", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1) {
                MutexKey = key
            }, _ => throw new InvalidOperationException("等待设备时取消不能调用业务。"));
            await AwaitSnapshotAsync(next, s => s.IsWaitingForMutex);
            await AwaitSnapshotAsync(cancelled, s => s.IsWaitingForMutex);
            Assert.Equal(new TaskOverview(3, 2, 1, 0, 0, 2, 0, 0), _center.GetOverview());
            Assert.Equal(new TaskOverview(2, 2, 0, 0, 0, 2, 0, 0), _center.GetOverview("B"));
            Assert.Equal(0, _center.GetOverview("b").Active);
            Assert.Throws<ArgumentException>(() => _center.GetOverview("A.read"));
            Assert.True(cancelled.Cancel());
            var result = await cancelled.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Cancelled, result.State);
            Assert.Equal(0, result.RunCount);
            Assert.False(result.IsWaitingForMutex);
            var independent = await _center.ScheduleAsync("A.other",
                new TaskSchedule.Once(DateTimeOffset.UtcNow) { MutexKey = "PLC.Line02" }, t => Task.Delay(120, t));
            Assert.Equal(ScheduledTaskState.Succeeded, (await independent.Completion.WaitAsync(Limit)).State);
            Assert.True(next.Snapshot.IsWaitingForMutex);
            Assert.Null(next.Snapshot.LastStartedAt);
            release.SetResult();
            Assert.Equal(ScheduledTaskState.Succeeded, (await next.Completion.WaitAsync(Limit)).State);
            await owner.Completion.WaitAsync(Limit);
            Assert.Equal(0, _center.GetOverview().Active);
        } finally { release.TrySetResult(); }
    }

    /// <summary>设备持有者不能通过其他任务间接等待自己的设备。被拒绝的等待不能影响后续任务使用设备。</summary>
    [Fact]
    public async Task MutexParticipatesInDirectAndIndirectWaitChecks() {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = await _center.ScheduleAsync("owner", new TaskSchedule.Once(DateTimeOffset.UtcNow) { MutexKey = "device" },
            async token => {
                entered.SetResult();
                await ready.Task.WaitAsync(token);
                var other = _center.Find("other")!;
                await Assert.ThrowsAsync<InvalidOperationException>(() => other.WaitAsync(token));
                await Assert.ThrowsAsync<InvalidOperationException>(() => _center.Find("middle")!.WaitAsync(token));
            });
        await entered.Task.WaitAsync(Limit);
        var other = await _center.ScheduleAsync("other", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1) {
            MutexKey = "device"
        }, _ => Task.CompletedTask);
        var middle = await _center.ScheduleAsync("middle", new TaskSchedule.Background(), async token => {
            var wait = other.WaitAsync(token);
            ready.SetResult();
            await wait;
        });
        var results = await Task.WhenAll(owner.Completion, middle.Completion, other.Completion).WaitAsync(Limit);
        Assert.All(results, result => Assert.Equal(ScheduledTaskState.Succeeded, result.State));
    }

    /// <summary>高并发争用同一设备时不重叠。业务异常也必须让出设备，避免后面的任务一直挂起。</summary>
    [Fact]
    public async Task MutexSerializesConcurrentRoundsEvenAfterFailures() {
        int active = 0, overlaps = 0;
        var plans = await Task.WhenAll(Enumerable.Range(0, 24).Select(i =>
            _center.ScheduleAsync($"station.{i}", new TaskSchedule.Once(DateTimeOffset.UtcNow) { MutexKey = "port" },
                async token => {
                    if (Interlocked.Increment(ref active) != 1) Interlocked.Increment(ref overlaps);
                    try {
                        await Task.Delay(8, token);
                        if (i % 3 == 0) throw new IOException("设备暂时离线");
                    } finally { Interlocked.Decrement(ref active); }
                })));
        var results = await Task.WhenAll(plans.Select(p => p.Completion)).WaitAsync(Limit);
        Assert.Equal(0, overlaps);
        Assert.Equal(8, results.Count(s => s.State == ScheduledTaskState.Failed));
        Assert.Equal(16, results.Count(s => s.State == ScheduledTaskState.Succeeded));
        Assert.All(results, s => Assert.Equal(1, s.RunCount));
    }

    /// <summary>重试属于同一业务轮次。首次失败不应提前触发停止策略，下一轮重新获得完整的重试额度。</summary>
    [Fact]
    public async Task RetryBudgetResetsForEachQuartzRound() {
        var attempts = 0;
        var rule = new TaskSchedule.Interval(TimeSpan.FromMilliseconds(150), Count: 2, StopOnFailure: true) {
            Retry = new TaskRetryPolicy(2, TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(15)),
            MaxConsecutiveFailures = 1
        };
        var plan = await _center.ScheduleAsync("read", rule, _ => {
            if (++attempts % 3 != 0) throw new TimeoutException("通信超时");
            return Task.CompletedTask;
        });
        var result = await plan.Completion.WaitAsync(Limit);
        Assert.Equal(ScheduledTaskState.Succeeded, result.State);
        Assert.Equal(6, attempts);
        Assert.Equal(2, result.RunCount);
        Assert.Equal(4, result.RetryCount);
        Assert.Equal(0, result.FailureCount);
        Assert.Null(result.NextRetryAt);
        Assert.Null(result.LastError);
        Assert.NotNull(result.LastSucceededAt);
    }

    /// <summary>所有尝试失败时只发布最后一次错误，且只投递一次失败通知。</summary>
    [Fact]
    public async Task RetryExhaustionNotifiesOnceWithFinalError() {
        int attempts = 0, notifications = 0;
        Exception? notified = null;
        var options = new OnceWorkOptions {
            OnFailure = failure => { notified = failure.Error; Interlocked.Increment(ref notifications); }
        };
        var plan = await _center.ScheduleAsync("PLC.read", new TaskSchedule.Once(DateTimeOffset.UtcNow, options) {
            Retry = new TaskRetryPolicy(2, TimeSpan.FromMilliseconds(10))
        }, _ => throw new IOException($"failure {++attempts}"));
        var result = await plan.Completion.WaitAsync(Limit);
        await _center.StopModuleAsync("PLC").WaitAsync(Limit);
        Assert.Equal(3, attempts);
        Assert.Equal(1, notifications);
        Assert.Equal(1, result.FailureCount);
        Assert.Equal(1, result.ConsecutiveFailures);
        Assert.Equal(2, result.RetryCount);
        Assert.Equal("failure 3", notified?.Message);
        Assert.Same(result.LastError, notified);
    }

    /// <summary>单轮期限覆盖退避。整条计划取消时保留取消语义，不提前增加重试计数或释放设备。</summary>
    /// <param name="cancel">主动取消或等待单轮超时。</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RetryBackoffSharesDeadlineAndDeviceLease(bool cancel) {
        var plan = await _center.ScheduleAsync("A.read", new TaskSchedule.Background {
            MutexKey = "PLC", Retry = new TaskRetryPolicy(2, TimeSpan.FromSeconds(30)),
            RunTimeout = cancel ? null : TimeSpan.FromMilliseconds(700)
        }, _ => throw new IOException());
        await AwaitSnapshotAsync(plan, s => s.NextRetryAt.HasValue);
        Assert.Equal(1, _center.GetOverview("A").Retrying);
        var other = await _center.ScheduleAsync("A.next", new TaskSchedule.Once(DateTimeOffset.UtcNow) {
            MutexKey = "PLC"
        }, _ => Task.CompletedTask);
        await AwaitSnapshotAsync(other, s => s.IsWaitingForMutex);
        if (cancel) Assert.True(plan.Cancel());
        var result = await plan.Completion.WaitAsync(Limit);
        Assert.Equal(cancel ? ScheduledTaskState.Cancelled : ScheduledTaskState.Failed, result.State);
        Assert.Null(result.NextRetryAt);
        Assert.Equal(0, result.RetryCount);
        if (cancel) Assert.Null(result.LastError);
        else Assert.IsType<TimeoutException>(result.LastError);
        Assert.Equal(ScheduledTaskState.Succeeded, (await other.Completion.WaitAsync(Limit)).State);
    }

    /// <summary>编程错误和 Quartz 原生停止指令由原有异常处理链决定，不能重复执行业务。</summary>
    [Fact]
    public async Task RetryDoesNotInterceptQuartzInstructionsOrProgrammingErrors() {
        foreach (var error in new Exception[] {
            new InvalidOperationException("配置无效"),
            new JobExecutionException("原生停止") { UnscheduleAllTriggers = true }
        }) {
            var plan = await _center.ScheduleAsync("native", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1) {
                Retry = new TaskRetryPolicy(3, TimeSpan.FromMilliseconds(10))
            }, _ => throw error);
            var result = await plan.Completion.WaitAsync(Limit);
            Assert.Same(error, result.LastError);
            Assert.Equal(0, result.RetryCount);
            Assert.Equal(1, result.FailureCount);
        }
    }

    /// <summary>无效策略在占用 ID 前失败，允许用原 ID 重新登记。</summary>
    [Fact]
    public async Task InvalidRetryOrMutexOptionsNeverReserveAnId() {
        Task<ITaskHandle> Add(TaskSchedule schedule) => _center.ScheduleAsync("invalid", schedule, _ => Task.CompletedTask);
        var delay = TimeSpan.FromSeconds(1);
        await Assert.ThrowsAsync<ArgumentException>(() => Add(new TaskSchedule.Background { MutexKey = " " }));
        await Assert.ThrowsAsync<ArgumentException>(() => Add(new TaskSchedule.Background { MutexTimeout = delay }));
        foreach (var timeout in new[] { TimeSpan.FromTicks(1), TimeSpan.MaxValue })
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Add(new TaskSchedule.Background {
                MutexKey = "PLC", MutexTimeout = timeout
            }));
        foreach (var retry in new TaskRetryPolicy[] {
            new(0, delay), new(1, TimeSpan.Zero), new(1, TimeSpan.MaxValue), new(1, delay, delay / 2), new(1, delay, TimeSpan.MaxValue)
        }) await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Add(new TaskSchedule.Background { Retry = retry }));
        Assert.Empty(_center.GetActive());
        Assert.Equal(ScheduledTaskState.Succeeded, (await (await Add(new TaskSchedule.Background())).Completion.WaitAsync(Limit)).State);
    }
}
