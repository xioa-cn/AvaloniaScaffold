namespace Scaffold.DependencyInjection.Background;

/// <summary>一次登记对应一个计划和一个完成信号；每日重排复用两者，只有下一次到期时刻会改变。</summary>
internal sealed class ScheduledPlan(DateTimeOffset due, TimeOnly? time, DailyWorkOptions? options,
    Func<CancellationToken, Task> work, CancellationToken token, long sequence) {
    internal DateTimeOffset Due { get; private set; } = due;
    internal TimeOnly? Time => time;
    internal DailyWorkOptions? Options => options;
    /// <summary>随每日计划跨天保留的连续失败次数。同一计划串行执行，跳过当天时不重置。</summary>
    internal long ConsecutiveFailures { get; set; }
    internal Func<CancellationToken, Task> Work => work;
    internal CancellationToken Token => token;
    internal long Sequence => sequence;
    internal OnceWorkOptions? OnceOptions { get; init; }
    /// <summary>每日规则的原定当地日期。与解析后的 Due 分开保存，处理跨日夏令时跳变时避免漏掉下一天。</summary>
    internal DateTime? OccurrenceDate { get; private set; }
    /// <summary>当前每日 occurrence 因 InvalidTimePolicy.Skip 被排成仅通知、不执行的工作项。</summary>
    internal bool SkipOccurrence { get; private set; }
    internal TaskCompletionSource<OnceWorkResult> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal CancellationTokenRegistration Registration;

    /// <summary>已暂停的计划保留取消登记，但不参加到期排序。</summary>
    internal bool Paused { get; set; }

    /// <summary>将时区和夏令时计算后的实际日期报告给中心，不在队列锁内调用。</summary>
    internal Action<DateTimeOffset>? OnScheduled { get; init; }

    /// <summary>统计实际迟到跳过，与可丢弃的业务通知相互独立。</summary>
    internal Action? OnSkipped { get; init; }

    /// <summary>在计划时区内，从今天起寻找下一个尚未过去的有效钟点；此方法只在计划不在索引中时调用。</summary>
    /// <param name="clock">提供当前时刻，以及未指定计划时区时使用的本地时区。</param>
    /// <param name="lastDate">上一次计划到期的本地日期（不是实际完成日期）；首次登记传 null。</param>
    /// <exception cref="InvalidOperationException">直到可表示的最后一天仍没有候选时刻，无法继续该计划。</exception>
    internal void SetNext(TimeProvider clock, DateTime? lastDate) {
        var zone = options!.TimeZone ?? clock.LocalTimeZone;
        var now = clock.GetUtcNow();
        var date = TimeZoneInfo.ConvertTime(now, zone).Date;
        if (lastDate is { } last && date < last) date = last;
        var remainingDays = (DateTime.MaxValue.Date - date).Days;
        for (var day = 0; day <= remainingDays; day++) {
            var candidateDate = date.AddDays(day);
            if (lastDate is { } previous && candidateDate <= previous) continue;
            var local = candidateDate + time!.Value.ToTimeSpan();
            var skipOccurrence = false;
            if (zone.IsInvalidTime(local)) {
                local = FirstValidLocalTime(zone, local);
                skipOccurrence = options.InvalidTime == InvalidTimePolicy.Skip;
            }
            var offset = zone.GetUtcOffset(local);
            if (zone.IsAmbiguousTime(local)) {
                if (options.AmbiguousTime == AmbiguousTimePolicy.Skip) continue;
                // 回拨后的两个候选表盘读数相同。按 UTC = 本地时间 − 偏移排序，而不是按偏移的正负命名。
                var offsets = zone.GetAmbiguousTimeOffsets(local);
                offset = options.AmbiguousTime == AmbiguousTimePolicy.Earlier
                    ? offsets.MinBy(value => local.Ticks - value.Ticks)
                    : offsets.MaxBy(value => local.Ticks - value.Ticks);
            }
            var utcTicks = local.Ticks - offset.Ticks;
            if (utcTicks < 0 || utcTicks > DateTime.MaxValue.Ticks) continue;
            var candidate = new DateTimeOffset(local, offset);
            if (candidate < now) continue;
            Due = candidate;
            OccurrenceDate = candidateDate;
            SkipOccurrence = skipOccurrence;
            OnScheduled?.Invoke(candidate);
            return;
        }
        throw new InvalidOperationException($"在可表示的日期范围内未找到 {zone.Id} 的下一次 {time}。");
    }

    /// <summary>在本地钟表时间中二分搜索夏令时缺口结束后的第一个有效刻度。</summary>
    private static DateTime FirstValidLocalTime(TimeZoneInfo zone, DateTime invalidLocal) {
        var lower = invalidLocal.Ticks;
        var upper = lower;
        var maximum = DateTime.MaxValue.Ticks;
        // 时区规则可能整日跳变。先按天扩展有效上界，再在缺口内精确定位到一个 tick。
        while (upper < maximum) {
            upper = upper > maximum - TimeSpan.TicksPerDay ? maximum : upper + TimeSpan.TicksPerDay;
            if (!zone.IsInvalidTime(new DateTime(upper, DateTimeKind.Unspecified))) break;
        }
        if (zone.IsInvalidTime(new DateTime(upper, DateTimeKind.Unspecified)))
            throw new InvalidOperationException($"无法解析时区 {zone.Id} 中的无效本地时间 {invalidLocal:O}。");

        while (upper - lower > 1) {
            var middle = lower + (upper - lower) / 2;
            if (zone.IsInvalidTime(new DateTime(middle, DateTimeKind.Unspecified))) lower = middle;
            else upper = middle;
        }
        return new DateTime(upper, DateTimeKind.Unspecified);
    }
}

/// <summary>模块用于登记计划的入口，也是执行器取项的队列。等待索引、关闭标记和唤醒信号由同一把锁保护。</summary>
internal sealed class ScheduledTimeQueue : IScheduledTimeWork, IDisposable {
    private readonly TimeProvider clock;
    internal ScheduledMetrics Metrics { get; }
    private int _disposed;
    public ScheduledTimeQueue(TimeProvider clock) {
        this.clock = clock;
        Metrics = new(() => Volatile.Read(ref _pending).Count);
    }
    private readonly Lock _gate = new();
    private static readonly TimeSpan ClockRecheckInterval = TimeSpan.FromSeconds(1);
    private ScheduledPlanIndex _pending = new();
    /// <summary>按完成任务定位本轮等待项，含已暂停的计划。取走或取消时同步移除。</summary>
    private readonly Dictionary<Task, ScheduledPlanIndex.Entry> _waiting = new();
    private TaskCompletionSource? _changed;
    private long _sequence;
    private bool _closed;
    private sealed class ExecutionScope(AsyncLocal<ExecutionScope?> owner, ExecutionScope? previous) : IDisposable {
        internal volatile bool Active = true;
        public void Dispose() {
            Active = false;
            owner.Value = previous;
        }
    }
    private readonly AsyncLocal<ExecutionScope?> _execution = new();

    /// <summary>标记当前异步执行流正在运行本队列的用户代码；退出时恢复上一层。用于防止误重入，不是安全隔离。</summary>
    internal IDisposable EnterCallback() {
        var scope = new ExecutionScope(_execution, _execution.Value);
        _execution.Value = scope;
        return scope;
    }

    /// <inheritdoc/>
    public Task ScheduleOnceAsync(DateTimeOffset executeAt, Func<CancellationToken, Task> work, CancellationToken cancellationToken = default) =>
        ScheduleOnceAsync(executeAt, work, cancellationToken, new OnceWorkOptions());

    /// <inheritdoc/>
    public Task<OnceWorkResult> ScheduleOnceAsync(DateTimeOffset executeAt, Func<CancellationToken, Task> work, CancellationToken cancellationToken, OnceWorkOptions options) {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(options);
        if (options.MaxLateness < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(options));
        ValidateExpiry(options.ExpireWhileWaiting, options.MaxLateness);
        WorkTimeout.Validate(options.RunTimeout);
        var plan = new ScheduledPlan(executeAt, null, null, work, cancellationToken, Interlocked.Increment(ref _sequence)) { OnceOptions = options };
        Enqueue(plan);
        return plan.Completion.Task;
    }

    /// <inheritdoc/>
    public Task ScheduleDailyAsync(TimeOnly time, Func<CancellationToken, Task> work, CancellationToken cancellationToken = default) =>
        ScheduleDailyAsync(time, work, cancellationToken, new DailyWorkOptions());

    /// <inheritdoc/>
    public Task ScheduleDailyAsync(TimeOnly time, Func<CancellationToken, Task> work, CancellationToken cancellationToken, DailyWorkOptions options) =>
        ScheduleDailyAsync(time, work, cancellationToken, options, null);

    /// <inheritdoc/>
    public Task ScheduleDailyAsync(TimeOnly time, Func<CancellationToken, Task> work, CancellationToken cancellationToken,
        DailyWorkOptions options, Action<DateTimeOffset>? onScheduled) =>
        ScheduleDailyAsync(time, work, cancellationToken, options, onScheduled, null);

    /// <inheritdoc/>
    public Task ScheduleDailyAsync(TimeOnly time, Func<CancellationToken, Task> work, CancellationToken cancellationToken,
        DailyWorkOptions options, Action<DateTimeOffset>? onScheduled, Action? onSkipped) {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(options);
        if (!Enum.IsDefined(options.AmbiguousTime) || !Enum.IsDefined(options.InvalidTime)
            || options.MaxLateness < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(options));
        ValidateExpiry(options.ExpireWhileWaiting, options.MaxLateness);
        if (options.MaxConsecutiveFailures is <= 0) throw new ArgumentOutOfRangeException(nameof(options.MaxConsecutiveFailures));
        WorkTimeout.Validate(options.RunTimeout);
        var plan = new ScheduledPlan(default, time, options, work, cancellationToken, Interlocked.Increment(ref _sequence)) {
            OnScheduled = onScheduled, OnSkipped = onSkipped
        };
        plan.SetNext(clock, null);
        Enqueue(plan);
        return plan.Completion.Task;
    }

    /// <summary>主动过期需要明确且可用定时器表示的迟到容限，普通迟到复核仍允许任意非负时长。</summary>
    /// <param name="enabled">是否要中止等待中的申请。</param>
    /// <param name="tolerance">从计划到期时刻起算的容限。</param>
    private static void ValidateExpiry(bool enabled, TimeSpan? tolerance) {
        if (enabled && (tolerance is null || tolerance.Value.Ticks > (uint.MaxValue - 2L) * TimeSpan.TicksPerMillisecond))
            throw new ArgumentOutOfRangeException(nameof(tolerance), "启用 ExpireWhileWaiting 时须指定 0 至 4294967293 毫秒的 MaxLateness。");
    }

    /// <inheritdoc/>
    public bool TrySetPaused(Task lifetime, bool paused) {
        lock (_gate) {
            if (_closed || !_waiting.TryGetValue(lifetime, out var entry) || entry.Plan.Paused == paused) return false;
            if (paused) _pending.Remove(entry);
            else _pending.Add(entry);
            entry.Plan.Paused = paused;
            Wake();
            return true;
        }
    }

    /// <summary>登记本轮到期项和取消回调。recurring 只供执行器重排；关闭时应结束旧计划，而不是接受新计划。</summary>
    internal void Enqueue(ScheduledPlan plan, bool recurring = false) {
        if (!recurring && _execution.Value is { Active: true })
            throw new InvalidOperationException("定点任务或通知回调执行期间不能向同一调度器登记任务。");
        lock (_gate) {
            if (_closed && !recurring) throw new InvalidOperationException("定点任务调度已停止。");
            if (_closed || plan.Token.IsCancellationRequested) { plan.Completion.TrySetCanceled(plan.Token); return; }
            var entry = _pending.Add(plan);
            _waiting.Add(plan.Completion.Task, entry);
            // 只移除本轮登记的快照。若 worker 已先取走它，取消由运行时的链接令牌处理。
            plan.Registration = plan.Token.Register(() => {
                lock (_gate) {
                    if (_closed || !_waiting.TryGetValue(plan.Completion.Task, out var current)
                        || !ReferenceEquals(current, entry)) return;
                    _waiting.Remove(plan.Completion.Task);
                    if (!plan.Paused) _pending.Remove(current);
                    plan.Completion.TrySetCanceled(plan.Token);
                    Wake();
                }
            });
            if (ReferenceEquals(_pending.Next, entry)) Wake();
        }
    }

    /// <summary>异步等待并独占取走一个到期项；返回 null 表示队列关闭，而不是暂时没有任务。</summary>
    internal async ValueTask<ScheduledPlan?> TakeDueAsync(CancellationToken token) {
        while (true) {
            Task changed;
            TimeSpan delay;
            lock (_gate) {
                if (_closed) return null;
                delay = Timeout.InfiniteTimeSpan;
                var now = clock.GetUtcNow();
                if (_pending.Next is { } next) {
                    if (next.Due <= now) {
                        // 读最早项、移除、解除排队取消登记都在锁内；出锁后只有取到它的 worker 负责执行。
                        _pending.Remove(next);
                        _waiting.Remove(next.Plan.Completion.Task);
                        next.Plan.Registration.Unregister();
                        return next.Plan;
                    }
                    delay = next.Due - now;
                    if (delay > ClockRecheckInterval) delay = ClockRecheckInterval;
                }
                _changed ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
                // 捕获本轮信号后才释放锁。即使 Wake 先于 WaitAsync 完成，此 Task 仍是已完成状态。
                // 空队列不轮询；有未来项时至多一秒重读墙上时钟，以感知校时或时钟跳变。
                changed = _changed.Task;
            }
            try { await changed.WaitAsync(delay, clock, token).ConfigureAwait(false); }
            catch (TimeoutException) { }
        }
    }

    // 调用方持有 _gate。让本轮所有等待者重查队首，新一轮等待再创建新的信号。
    private void Wake() { _changed?.TrySetResult(); _changed = null; }

    public void Dispose() {
        Complete();
        if (Interlocked.Exchange(ref _disposed, 1) == 0) Metrics.Dispose();
    }

    /// <summary>锁内封闭并摘下等待索引，锁外批量结束等待项。正常关闭记取消，调度器故障则传播异常；不接管已出队项。</summary>
    internal void Complete(Exception? failure = null) {
        ScheduledPlan[] detached;
        lock (_gate) {
            if (_closed) return;
            _closed = true;
            detached = _waiting.Values.Select(item => item.Plan).ToArray();
            _waiting.Clear();
            Volatile.Write(ref _pending, new());
            Wake();
        }
        foreach (var plan in detached) {
            plan.Registration.Unregister();
            if (failure is null) plan.Completion.TrySetCanceled();
            else plan.Completion.TrySetException(failure);
        }
    }
}
