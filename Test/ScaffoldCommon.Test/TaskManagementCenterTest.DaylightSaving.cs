using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Scaffold.DependencyInjection.Background;
using Scaffold.DependencyInjection.Shared;
using Scaffold.TaskManagementCenter;

namespace ScaffoldCommon.Test;

public sealed partial class TaskManagementCenterTest {
    private static readonly TimeZoneInfo EasternTime = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");

    [Fact]
    public async Task DailyMovesInvalidSpringForwardTimeToFirstValidTime() {
        var clock = new ManualTimeProvider(new DateTimeOffset(2024, 3, 10, 6, 59, 0, TimeSpan.Zero), EasternTime);
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton<TimeProvider>(clock);
        builder.Services.AddTaskManagementCenter().AddSharedService();
        using var host = builder.Build();
        await host.StartAsync();
        try {
            var ran = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var timerCount = clock.TimerCount;
            var handle = await host.Services.GetRequiredService<ITaskManagementCenter>().ScheduleAsync(
                "DST.Move", new TaskSchedule.Daily(new TimeOnly(2, 30), new DailyWorkOptions {
                    TimeZone = EasternTime, MaxLateness = null
                }), _ => { ran.TrySetResult(); return Task.CompletedTask; });

            Assert.Equal(new DateTimeOffset(2024, 3, 10, 7, 0, 0, TimeSpan.Zero), handle.Snapshot.NextRunTime);
            await WaitUntilAsync(() => clock.TimerCount > timerCount);
            clock.Advance(TimeSpan.FromMinutes(2));
            await ran.Task.WaitAsync(Limit);
            Assert.Equal(1, handle.Snapshot.RunCount);
            await WaitUntilAsync(() => handle.Snapshot.NextRunTime == new DateTimeOffset(2024, 3, 11, 6, 30, 0, TimeSpan.Zero));
            Assert.Equal(new DateTimeOffset(2024, 3, 11, 6, 30, 0, TimeSpan.Zero), handle.Snapshot.NextRunTime);
        } finally { await host.StopAsync(Limit); }
    }

    [Fact]
    public async Task DailyInvalidSpringForwardTimeCanBeSkippedAndReported() {
        var clock = new ManualTimeProvider(new DateTimeOffset(2024, 3, 10, 6, 59, 0, TimeSpan.Zero), EasternTime);
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton<TimeProvider>(clock);
        builder.Services.AddTaskManagementCenter().AddSharedService();
        using var host = builder.Build();
        await host.StartAsync();
        try {
            var notified = new TaskCompletionSource<DailyWorkSkipped>(TaskCreationOptions.RunContinuationsAsynchronously);
            var timerCount = clock.TimerCount;
            var handle = await host.Services.GetRequiredService<ITaskManagementCenter>().ScheduleAsync(
                "DST.Skip", new TaskSchedule.Daily(new TimeOnly(2, 30), new DailyWorkOptions {
                    TimeZone = EasternTime, MaxLateness = null, InvalidTime = InvalidTimePolicy.Skip,
                    OnSkippedAsync = (item, _) => { notified.TrySetResult(item); return ValueTask.CompletedTask; }
                }), _ => throw new Xunit.Sdk.XunitException("Skipped occurrence must not enter business code."));

            Assert.Equal(new DateTimeOffset(2024, 3, 10, 7, 0, 0, TimeSpan.Zero), handle.Snapshot.NextRunTime);
            await WaitUntilAsync(() => clock.TimerCount > timerCount);
            clock.Advance(TimeSpan.FromMinutes(2));
            var skipped = await notified.Task.WaitAsync(Limit);
            Assert.Equal(new DateTimeOffset(2024, 3, 10, 7, 0, 0, TimeSpan.Zero), skipped.ScheduledAt);
            await WaitUntilAsync(() => handle.Snapshot.NextRunTime == new DateTimeOffset(2024, 3, 11, 6, 30, 0, TimeSpan.Zero));
            Assert.Equal(0, handle.Snapshot.RunCount);
            Assert.Equal(1, handle.Snapshot.SkippedCount);
            Assert.Equal(new DateTimeOffset(2024, 3, 11, 6, 30, 0, TimeSpan.Zero), handle.Snapshot.NextRunTime);
        } finally { await host.StopAsync(Limit); }
    }

    private static async Task WaitUntilAsync(Func<bool> condition) {
        var end = DateTime.UtcNow + Limit;
        while (!condition() && DateTime.UtcNow < end) await Task.Delay(10);
        Assert.True(condition());
    }

    private sealed class ManualTimeProvider(DateTimeOffset initialTime, TimeZoneInfo zone) : TimeProvider {
        private readonly Lock _gate = new();
        private readonly List<ManualTimer> _timers = [];
        private DateTimeOffset _now = initialTime;

        public override TimeZoneInfo LocalTimeZone => zone;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override DateTimeOffset GetUtcNow() { lock (_gate) return _now; }
        public override long GetTimestamp() { lock (_gate) return _now.UtcTicks; }
        internal int TimerCount { get { lock (_gate) return _timers.Count; } }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) {
            ArgumentNullException.ThrowIfNull(callback);
            var timer = new ManualTimer(this, callback, state);
            lock (_gate) _timers.Add(timer);
            timer.Change(dueTime, period);
            return timer;
        }

        internal void Advance(TimeSpan amount) {
            if (amount < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(amount));
            List<(TimerCallback Callback, object? State)> callbacks = [];
            lock (_gate) {
                _now += amount;
                foreach (var timer in _timers) timer.CollectDueLocked(_now, callbacks);
            }
            foreach (var (callback, state) in callbacks) callback(state);
        }

        private sealed class ManualTimer(ManualTimeProvider owner, TimerCallback callback, object? state) : ITimer {
            private long _dueAt = long.MaxValue;
            private long _period = -1;
            private bool _disposed;

            public bool Change(TimeSpan dueTime, TimeSpan period) {
                lock (owner._gate) {
                    if (_disposed) return false;
                    _period = period == Timeout.InfiniteTimeSpan ? -1 : Math.Max(0, period.Ticks);
                    _dueAt = dueTime == Timeout.InfiniteTimeSpan ? long.MaxValue
                        : owner._now.UtcTicks + Math.Max(0, dueTime.Ticks);
                    return true;
                }
            }

            internal void CollectDueLocked(DateTimeOffset now, List<(TimerCallback Callback, object? State)> callbacks) {
                if (_disposed || _dueAt > now.UtcTicks) return;
                callbacks.Add((callback, state));
                if (_period <= 0) _dueAt = long.MaxValue;
                else {
                    do { _dueAt += _period; } while (_dueAt <= now.UtcTicks && _dueAt < long.MaxValue - _period);
                }
            }

            public void Dispose() {
                lock (owner._gate) { _disposed = true; owner._timers.Remove(this); }
            }

            public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
        }
    }
}
