using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Quartz;
using Scaffold.DependencyInjection.Background;
using Scaffold.DependencyInjection.Shared;
using Scaffold.TaskManagementCenter;

namespace ScaffoldCommon.Test;

public sealed partial class TaskManagementCenterTest : IAsyncLifetime {
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);
    private readonly IHost _host;
    private readonly ITaskManagementCenter _center;
    private readonly List<string> _events = [];

    public TaskManagementCenterTest() {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddScoped(_ => new ScopedJob(_events));
        builder.Services.AddTransient<InstructionJob>();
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

    private sealed class TestLogFactory : ILoggerFactory {
        public readonly ConcurrentQueue<string> Categories = new();
        public readonly ConcurrentQueue<(string Category, LogLevel Level, string Message, Exception? Error)> Entries = new();
        public bool Disposed { get; private set; }
        public bool ThrowOnWrite { get; set; }

        public ILogger CreateLogger(string categoryName) {
            Categories.Enqueue(categoryName);
            return new TestLogger(this, categoryName);
        }

        public void AddProvider(ILoggerProvider provider) => throw new NotSupportedException();
        public void Dispose() => Disposed = true;

        private sealed class TestLogger(TestLogFactory factory, string category) : ILogger {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) {
                if (factory.ThrowOnWrite) throw new IOException("Log provider unavailable");
                factory.Entries.Enqueue((category, logLevel, formatter(state, exception), exception));
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OptionalLoggerFactoryOnlyAffectsCenterAndMonitor(bool useCustomFactory) {
        using var root = new TestLogFactory();
        using var custom = new TestLogFactory();
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton<ILoggerFactory>(root);
        builder.Services.AddQuartz(q => q.ConfigureScheduler(o => o.InstanceName = "logging-test"));
        if (useCustomFactory) builder.Services.AddTaskManagementCenter(custom);
        else builder.Services.AddTaskManagementCenter();
        builder.Services.AddTaskManagementCenter().AddSharedService();
        var host = builder.Build();
        await using ((IAsyncDisposable)host) {
            await host.StartAsync();
            try {
                Assert.Same(root, host.Services.GetRequiredService<ILoggerFactory>());
                var center = host.Services.GetRequiredService<ITaskManagementCenter>();
                var error = new FormatException("Expected test failure");
                var handle = await center.ScheduleAsync("logging.job", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1),
                    _ => throw error);
                Assert.Equal(ScheduledTaskState.Failed, (await handle.Completion.WaitAsync(Limit)).State);

                var selected = useCustomFactory ? custom : root;
                const string category = "Scaffold.TaskManagementCenter.TaskManagementCenter";
                Assert.Contains("Scaffold.TaskManagementCenter.TaskMonitorService", selected.Categories);
                var entries = selected.Entries.Where(e => e.Category == category && e.Message.Contains("logging.job")).ToArray();
                Assert.Same(error, Assert.Single(entries, e => e.Level == LogLevel.Error).Error);
                Assert.Contains(entries, e => e.Message.Contains("Failed"));
                Assert.DoesNotContain((useCustomFactory ? root : custom).Entries, e => e.Category == category);

                if (useCustomFactory) {
                    // 外部日志写入失败时，任务结果和 ID 释放不应受影响。
                    custom.ThrowOnWrite = true;
                    var next = await center.ScheduleAsync("logging.job", new TaskSchedule.Background(), _ => Task.CompletedTask);
                    Assert.Equal(ScheduledTaskState.Succeeded, (await next.Completion.WaitAsync(Limit)).State);
                    Assert.Null(center.Find("logging.job"));
                }
            } finally { await host.StopAsync(Limit); }
        }
        Assert.False(custom.Disposed);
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
    public async Task SnapshotTimestampsTrackRegistrationStartAndFinish() {
        var before = DateTimeOffset.UtcNow;
        var future = await _center.ScheduleAsync("future", new TaskSchedule.Once(before.AddHours(1)), _ => Task.CompletedTask);
        var waiting = future.Snapshot;
        Assert.InRange(waiting.RegisteredAt, before, DateTimeOffset.UtcNow);
        Assert.Null(waiting.LastStartedAt);
        Assert.Null(waiting.LastFinishedAt);
        future.Cancel();
        var cancelled = await future.Completion.WaitAsync(Limit);
        Assert.Equal(waiting.RegisteredAt, cancelled.RegisteredAt);
        Assert.Null(cancelled.LastStartedAt);
        Assert.Null(cancelled.LastFinishedAt);

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var task = await _center.ScheduleAsync("running", new TaskSchedule.Background(), token => {
            started.SetResult();
            return release.Task.WaitAsync(token);
        });
        await started.Task.WaitAsync(Limit);
        var running = task.Snapshot;
        release.SetResult();
        var finished = await task.Completion.WaitAsync(Limit);
        Assert.Equal(ScheduledTaskState.Running, running.State);
        Assert.NotNull(running.LastStartedAt);
        Assert.True(running.LastStartedAt >= running.RegisteredAt);
        Assert.Null(running.LastFinishedAt);
        Assert.Equal(running.RegisteredAt, finished.RegisteredAt);
        Assert.Equal(running.LastStartedAt, finished.LastStartedAt);
        Assert.True(finished.LastFinishedAt >= finished.LastStartedAt);
        Assert.Equal(TimeSpan.Zero, finished.RegisteredAt.Offset);
        Assert.Equal(TimeSpan.Zero, finished.LastStartedAt?.Offset);
        Assert.Equal(TimeSpan.Zero, finished.LastFinishedAt?.Offset);
    }

    [Fact]
    public async Task PrivateCancellationIsOneFailureAcrossAllExecutors() {
        using var operation = new CancellationTokenSource();
        operation.Cancel();
        var notified = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskSchedule[] rules = [
            new TaskSchedule.Background(),
            new TaskSchedule.Once(DateTimeOffset.UtcNow, new OnceWorkOptions {
                OnFailure = failure => notified.TrySetResult(failure.Error)
            }),
            new TaskSchedule.Interval(TimeSpan.FromSeconds(1), StopOnFailure: true),
            new TaskSchedule.Cron("0/1 * * * * ?", StopOnFailure: true)
        ];
        foreach (var rule in rules) {
            var result = await Run(rule);
            if (rule is TaskSchedule.Once) Assert.Same(result.LastError, await notified.Task.WaitAsync(Limit));
        }
        await Run(new TaskSchedule.Daily(TimeOnly.FromDateTime(DateTime.UtcNow.AddMilliseconds(500)),
            new DailyWorkOptions { TimeZone = TimeZoneInfo.Utc, StopOnFailure = true }));

        async Task<TaskSnapshot> Run(TaskSchedule rule) {
            var task = await _center.ScheduleAsync("private-cancel", rule, _ => Task.FromCanceled(operation.Token));
            var result = await task.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Failed, result.State);
            Assert.Equal(1, result.RunCount);
            Assert.Equal(1, result.FailureCount);
            var cause = Assert.IsAssignableFrom<OperationCanceledException>(result.LastError?.InnerException);
            Assert.Equal(operation.Token, cause.CancellationToken);
            return result;
        }
    }

    [Fact]
    public async Task PrivateCancellationCanContinueButHandleCancellationIsNotAFailure() {
        using var operation = new CancellationTokenSource();
        operation.Cancel();
        var calls = 0;
        var plan = await _center.ScheduleAsync("continue", new TaskSchedule.Interval(TimeSpan.FromMilliseconds(50), 2),
            _ => ++calls == 1 ? Task.FromCanceled(operation.Token) : Task.CompletedTask);
        var result = await plan.Completion.WaitAsync(Limit);
        Assert.Equal(ScheduledTaskState.Succeeded, result.State);
        Assert.Equal(2, result.RunCount);
        Assert.Equal(1, result.FailureCount);

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = await _center.ScheduleAsync("cancel", new TaskSchedule.Once(DateTimeOffset.UtcNow), token => {
            entered.SetResult();
            return Task.Delay(Timeout.InfiniteTimeSpan, token);
        });
        await entered.Task.WaitAsync(Limit);
        running.Cancel();
        var cancelled = await running.Completion.WaitAsync(Limit);
        Assert.Equal(ScheduledTaskState.Cancelled, cancelled.State);
        Assert.Equal(0, cancelled.FailureCount);
        Assert.Null(cancelled.LastError);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExistingQuartzRunsWithExactlyOneHostedService(bool alreadyHosted) {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddQuartz(q => q.ConfigureScheduler(options => options.InstanceName = "existing-quartz"));
        if (alreadyHosted) builder.Services.AddQuartzHostedService();
        builder.Services.AddTaskManagementCenter();
        var host = builder.Build();
        await using var lifetime = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            Assert.Single(host.Services.GetServices<IHostedService>().OfType<QuartzHostedService>());
            var scheduler = await host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
            Assert.Equal("existing-quartz", scheduler.SchedulerName);
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            var plan = await center.ScheduleAsync("tick", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1),
                _ => Task.CompletedTask);
            Assert.Equal(ScheduledTaskState.Succeeded, (await plan.Completion.WaitAsync(Limit)).State);
        } finally { await host.StopAsync(Limit); }
    }

    [Fact]
    public async Task SharedMonitorLeavesRecurringPlansIndependentAndStopsWithHost() {
        // 构造函数连续调用了两次 AddTaskManagementCenter，Host 仍应只有一个巡检服务。
        var monitor = Assert.Single(_host.Services.GetServices<IHostedService>(),
            service => service.GetType().Name == "TaskMonitorService");
        var worker = Assert.IsAssignableFrom<BackgroundService>(monitor);
        var rule = new TaskSchedule.Cron("0 0 8 ? * MON-FRI", TimeZoneInfo.Utc);
        var plans = await Task.WhenAll(Enumerable.Range(0, 32).Select(i =>
            _center.ScheduleAsync($"watch.{i}", rule, _ => Task.CompletedTask)));
        await Task.Delay(1200);
        Assert.Equal(plans.Length, _center.GetActive().Count);
        var removed = plans[0];
        Assert.True(removed.Cancel());
        Assert.Equal(ScheduledTaskState.Cancelled, (await removed.Completion.WaitAsync(Limit)).State);
        var replacement = await _center.ScheduleAsync(removed.Snapshot.Id, rule, _ => Task.CompletedTask);
        Assert.False(removed.Cancel());
        Assert.Same(replacement, _center.Find(removed.Snapshot.Id));
        Assert.Equal(plans.Length, _center.GetActive().Count);

        await _host.StopAsync(Limit);
        Assert.True(worker.ExecuteTask?.IsCompleted);
        Assert.Empty(_center.GetActive());
        Assert.All(plans.Append(replacement), plan => Assert.Equal(ScheduledTaskState.Cancelled, plan.Snapshot.State));
    }

    [Fact]
    public async Task MissedFinalCronFireReleasesIdAndDoesNotAffectNextRegistration() {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddScaffoldQuartz(q => {
            q.ConfigureScheduler(options => options.InstanceName = "cron-misfire");
            q.UseInMemoryStore(store => store.MisfireThreshold = TimeSpan.FromMilliseconds(200));
        });
        builder.Services.AddTaskManagementCenter();
        var host = builder.Build();
        await using var lifetime = (IAsyncDisposable)host;
        await host.StartAsync();
        try {
            var scheduler = await host.Services.GetRequiredService<ISchedulerFactory>().GetScheduler();
            var center = host.Services.GetRequiredService<ITaskManagementCenter>();
            await scheduler.Standby();
            var rule = OneFire();
            var missed = await center.ScheduleAsync("final", rule, _ => throw new InvalidOperationException());
            var sameTime = await center.ScheduleAsync("another", rule, _ => throw new InvalidOperationException());
            var cancelled = await center.ScheduleAsync("cancelled", rule, _ => throw new InvalidOperationException());
            cancelled.Cancel();
            Assert.Equal(ScheduledTaskState.Cancelled, (await cancelled.Completion.WaitAsync(Limit)).State);
            await Task.Delay(2600);
            // 暂停中的触发器尚未由 Quartz 判定为跳过，不能仅凭时间到达就释放 ID。
            Assert.False(missed.Completion.IsCompleted);
            Assert.False(sameTime.Completion.IsCompleted);
            await scheduler.Start();
            var result = await missed.Completion.WaitAsync(Limit);
            Assert.Equal(ScheduledTaskState.Skipped, (await sameTime.Completion.WaitAsync(Limit)).State);
            Assert.Null(center.Find("another"));
            Assert.Equal(ScheduledTaskState.Skipped, result.State);
            Assert.Equal(0, result.RunCount);
            Assert.Equal(0, result.FailureCount);
            Assert.Null(center.Find("final"));
            Assert.False(await scheduler.Exists(new JobKey("final", "Scaffold.TaskManagementCenter")));

            // 真正执行的末轮即使运行较久，触发器也已经没有下次时间。中心必须等到业务退出。
            var next = await center.ScheduleAsync("final", OneFire(), token => Task.Delay(1500, token));
            Assert.Equal(ScheduledTaskState.Succeeded, (await next.Completion.WaitAsync(Limit)).State);
            Assert.Equal(1, next.Snapshot.RunCount);
        } finally { await host.StopAsync(Limit); }

        static TaskSchedule.Cron OneFire() {
            var at = DateTimeOffset.UtcNow.AddSeconds(2);
            return new TaskSchedule.Cron($"{at.Second} {at.Minute} {at.Hour} {at.Day} {at.Month} ? {at.Year}", TimeZoneInfo.Utc);
        }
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
