using Scaffold.DependencyInjection.Background;

namespace Scaffold.TaskManagementCenter;

/// <summary>追踪同一 Host 中的任务和定点通知等待关系。排队任务还依赖同池业务释放执行位置。</summary>
/// <remarks>
/// 例如四个定点任务都在等后台任务 B，B 又等待排队的定点任务 C。即使没有人直接等待自己，
/// C 仍需要前四个任务释放执行位置。对这种回到原池的等待链，沿用直接等待的保守规则，提前拒绝。
/// </remarks>
/// <param name="options">中心启动时读取的设备等待上限和可选熔断策略。</param>
/// <param name="clock">使用同一单调时钟计算等待、持有和冷却时间。</param>
internal sealed class TaskWaitGraph(TaskManagementOptions options, TimeProvider clock) {
    /// <summary>共享执行位置的任务类别。每个中心有自己的等待图，不跨 Host 关联。</summary>
    internal enum Pool {
        /// <summary>后台串行队列。</summary>
        Background,
        /// <summary>单次和每日共用的定点队列。</summary>
        Scheduled,
        /// <summary>Interval 和 Cron 共用的 Quartz 执行池。</summary>
        Quartz
    }

    /// <summary>添加依赖和检查循环必须原子完成。遍历时不获取登记表锁或句柄锁。</summary>
    private readonly Lock _gate = new();

    /// <summary>节点使用原始句柄、通知分组或设备队列实例，避免 ID 复用或跨模块共用业务分组串联依赖。</summary>
    private readonly Dictionary<object, List<object>> _edges = new(ReferenceEqualityComparer.Instance);

    /// <summary>每台设备一条 FIFO 队列。首节点持有设备，其余节点按实际申请顺序等待。</summary>
    private readonly Dictionary<string, LinkedList<DeviceLease>> _devices = new(StringComparer.Ordinal);

    /// <summary>所有设备队列中排在队首之后的 Quartz 申请数。交接和取消都在图锁内同步归还名额。</summary>
    private int _quartzWaiters;

    /// <summary>设备故障只记录失败次数和单调时间戳，不持有业务异常、任务或设备连接。</summary>
    private readonly Dictionary<string, (int Count, long At)> _failures = new(StringComparer.Ordinal);

    /// <summary>下一次允许清除闲置故障记录的检查基准，避免每次轮询都扫描所有设备。</summary>
    private long _lastSweep = clock.GetTimestamp();

    /// <summary>按设备共享每轮最终通信结果。冷却后仍由 FIFO 队首独占试探，成功后清除记录。</summary>
    /// <param name="key">当前业务持有的设备键。</param>
    /// <param name="failure">业务通信的最终异常。成功传 null，协作取消或容器错误不调用此方法。</param>
    internal void ReportCommunication(string key, Exception? failure) {
        if (options.DeviceFailureThreshold is not { } threshold) return;
        lock (_gate) {
            if (failure is null) {
                _failures.Remove(key);
            } else if (failure is IOException or System.Net.Sockets.SocketException or TimeoutException) {
                var now = clock.GetTimestamp();
                TrimInactiveLocked(now);
                var count = _failures.GetValueOrDefault(key).Count;
                _failures[key] = (count < threshold ? count + 1 : threshold, now);
            }
        }
    }

    /// <summary>每分钟至多扫描一次，一整天没有新故障且冷却结束的空闲设备不再保留。无需为每个键启动定时器。</summary>
    /// <param name="now">持有图锁时读取的单调时间戳。</param>
    private void TrimInactiveLocked(long now) {
        if (clock.GetElapsedTime(_lastSweep, now) < TimeSpan.FromMinutes(1)) return;
        _lastSweep = now;
        foreach (var (key, failure) in _failures) {
            var elapsed = clock.GetElapsedTime(failure.At, now);
            if (elapsed >= TimeSpan.FromDays(1) && elapsed >= options.DeviceCooldown && !_devices.ContainsKey(key))
                _failures.Remove(key);
        }
    }

    /// <summary>只限制达到阈值且仍在冷却的设备，排队期间前一轮也可能刚好触发熔断。</summary>
    /// <param name="key">本次申请的设备键。</param>
    private void CheckCircuitLocked(string key) {
        if (options.DeviceFailureThreshold is not { } threshold || !_failures.TryGetValue(key, out var failure)) return;
        var elapsed = clock.GetElapsedTime(failure.At);
        if (elapsed >= TimeSpan.FromDays(1) && elapsed >= options.DeviceCooldown) _failures.Remove(key);
        else if (failure.Count >= threshold && elapsed < options.DeviceCooldown)
            throw new InvalidOperationException($"设备“{key}”连续通信失败，仍在冷却，暂不执行业务。");
    }

    /// <summary>在同一时刻读取持有者和排队时长，图锁内只访问固定的登记标识，不读取句柄快照。</summary>
    internal IReadOnlyList<DeviceSnapshot> GetDevices() {
        var result = new List<DeviceSnapshot>();
        lock (_gate) {
            var now = clock.GetTimestamp();
            var utc = clock.GetUtcNow();
            TrimInactiveLocked(now);
            foreach (var key in _devices.Keys.Union(_failures.Keys, StringComparer.Ordinal)) {
                var queue = _devices.GetValueOrDefault(key);
                var owner = queue?.First?.Value;
                var failure = _failures.GetValueOrDefault(key);
                var remaining = failure.Count >= options.DeviceFailureThreshold
                    ? options.DeviceCooldown - clock.GetElapsedTime(failure.At, now) : TimeSpan.Zero;
                var waiting = new List<DeviceWaiter>();
                for (var node = queue?.First?.Next; node is not null; node = node.Next) {
                    var lease = node.Value;
                    waiting.Add(new(lease.Owner.Id, lease.Owner.RegistrationId, clock.GetElapsedTime(lease.Since, now)));
                }
                result.Add(new(key, owner?.Owner.Id, owner?.Owner.RegistrationId,
                    owner is null ? null : clock.GetElapsedTime(owner.Since, now), waiting.ToArray(), failure.Count,
                    remaining > TimeSpan.Zero ? utc + remaining : null));
            }
        }
        result.Sort(static (left, right) => string.CompareOrdinal(left.MutexKey, right.MutexKey));
        return result;
    }

    /// <summary>独立的设备申请。取消、等待超时和正常释放都摘除同一节点，只有队首退出才移交设备。</summary>
    /// <param name="graph">当前 Host 的等待图。</param>
    /// <param name="key">设备键，最后一个节点退出时移除该键。</param>
    /// <param name="entry">本次申请对应的原始句柄。</param>
    private sealed class DeviceLease(TaskWaitGraph graph, string key, ManagedTask entry) : IDisposable {
        /// <summary>查询当前持有者，用于检查设备等待与显式等待之间的循环。</summary>
        internal ManagedTask Owner { get; } = entry;

        /// <summary>排队时为申请时刻，成为队首时重置为实际交接时刻。</summary>
        internal long Since;

        /// <summary>只给实际排队的节点创建信号。异步执行延续，业务不会在图锁内运行。</summary>
        internal TaskCompletionSource? Granted;

        /// <summary>等待取消时可直接删除自己的节点，无需遍历其他申请。</summary>
        internal LinkedListNode<DeviceLease>? Node;

        /// <summary>即使取消和交接同时发生，也只交接一次，不能跳过队首或释放别人的设备。</summary>
        public void Dispose() {
            lock (graph._gate) {
                if (Node?.List is not { } queue) return;
                var owner = queue.First == Node;
                // 队首释放时，下一个节点成为持有者。队中节点撤销时，退出等待的是它自己。
                // 在唤醒前归还名额，避免等待者的异步延续尚未运行就误拒绝下一笔申请。
                var leavingWait = owner ? Node.Next : Node;
                if (leavingWait?.Value.Owner.ExecutorPool == Pool.Quartz) graph._quartzWaiters--;
                queue.Remove(Node);
                Node = null;
                if (queue.First is null) graph._devices.Remove(key);
                else if (owner) {
                    queue.First.Value.Since = graph.Timestamp();
                    queue.First.Value.Granted!.TrySetResult();
                }
            }
        }
    }

    /// <summary>为内部设备节点提供与查询一致的单调时间戳。</summary>
    private long Timestamp() => clock.GetTimestamp();

    /// <summary>按到达顺序申请设备。每个等待者依赖自己的前驱，交接或取消时链表同步更新依赖。</summary>
    /// <param name="entry">已经到期的计划。</param>
    /// <param name="key">已校验的设备互斥键。</param>
    /// <param name="token">本次申请的取消或等待期限令牌。</param>
    /// <returns>取得设备的凭据，业务退出、迟到跳过或撤销执行时必须释放。</returns>
    internal async ValueTask<IDisposable> AcquireAsync(ManagedTask entry, string key, CancellationToken token) {
        var lease = new DeviceLease(this, key, entry);
        IDisposable dependency;
        lock (_gate) {
            token.ThrowIfCancellationRequested();
            CheckCircuitLocked(key);
            lease.Since = clock.GetTimestamp();
            if (!_devices.TryGetValue(key, out var queue)) {
                _devices.Add(key, queue = new());
                lease.Node = queue.AddLast(lease);
                return lease;
            }
            // 仅在确实要等待设备时检查。达到上限后不能再异步等待名额，否则仍会占住 Quartz 的执行位置。
            var quartz = entry.ExecutorPool == Pool.Quartz;
            if (quartz && _quartzWaiters >= options.MaxQuartzMutexWaiters)
                throw new InvalidOperationException($"Quartz 等待设备的轮次已达上限（{options.MaxQuartzMutexWaiters}），无法排队等待设备“{key}”。");
            lease.Node = queue.AddLast(lease);
            // 先在图锁内接到队尾，检查整条前驱链。拒绝时尚未计费，也没有向外发布此节点。
            try { dependency = ReserveLocked(entry, [lease]); }
            catch {
                queue.Remove(lease.Node);
                throw;
            }
            lease.Granted = new(TaskCreationOptions.RunContinuationsAsynchronously);
            if (quartz) _quartzWaiters++;
        }
        try {
            using (dependency) await lease.Granted.Task.WaitAsync(token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            lock (_gate) CheckCircuitLocked(key);
            return lease;
        } catch {
            lease.Dispose();
            throw;
        }
    }

    /// <summary>业务轮次或登记的所有通知结束后，清除其遗留的等待边。</summary>
    /// <param name="caller">刚退出的业务句柄或已排空的内部通知组。</param>
    internal void Exit(object caller) {
        lock (_gate) _edges.Remove(caller);
    }

    /// <summary>单次或批量等待的占位。退出时仅移除本次添加的边，保留同一调用方的其他等待。</summary>
    /// <param name="owner">当前中心的等待图。</param>
    /// <param name="caller">发起等待的业务计划或通知组。</param>
    /// <param name="targets">登记时实际使用的依赖列表，防止旧轮次清理影响新轮次。</param>
    /// <param name="batch">此次原子登记的全部目标。</param>
    private sealed class Reservation(TaskWaitGraph owner, object caller, List<object> targets,
        object[] batch) : IDisposable {
        /// <summary>等待结束、取消或异常时撤销本次登记。</summary>
        public void Dispose() {
            lock (owner._gate) {
                foreach (var target in batch) targets.Remove(target);
                if (targets.Count == 0 && ReferenceEquals(owner._edges.GetValueOrDefault(caller), targets))
                    owner._edges.Remove(caller);
            }
        }
    }

    /// <summary>在关闭模块或发出取消请求前检查整批目标，包含可能在业务退出后继续运行的通知。</summary>
    /// <param name="tasks">要等待的原始登记，允许为空，例如模块中只剩下未排空的通知。</param>
    /// <param name="notifications">仅停止模块时传入。即使当前没有排队通知，业务退出前也可能产生最后一次通知。</param>
    /// <returns>等待期间持有的凭据。外部调用或空批次无需登记。</returns>
    internal IDisposable? Reserve(ManagedTask[] tasks, ScheduledNotificationGroup[]? notifications = null) {
        object? caller = (object?)ManagedTask.CurrentFor(this) ?? ScheduledNotificationGroup.CurrentGroup;
        if (caller is null) return null;
        object[] batch = notifications is { Length: > 0 } ? [.. tasks, .. notifications] : tasks;
        if (batch.Length == 0) return null;
        lock (_gate) return ReserveLocked(caller, batch);
    }

    /// <summary>在图锁内一次检查所有显式和隐式依赖，确认无环后才添加等待关系。</summary>
    /// <param name="caller">等待业务、模块通知或设备的当前节点。</param>
    /// <param name="batch">本次需要等待的所有节点。</param>
    /// <returns>仅解除本次等待的凭据。</returns>
    private IDisposable ReserveLocked(object caller, object[] batch) {
        var pending = new Stack<object>(batch);
        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var expanded = new HashSet<Pool>();
        while (pending.TryPop(out var item)) {
            if (!visited.Add(item) || item is ManagedTask { IsCompleted: true }) continue;
            if (ReferenceEquals(item, caller))
                throw new InvalidOperationException("任务、执行器或定点通知之间存在循环等待，请先退出当前回调或调整执行顺序。");

            // 逐段检查 FIFO 前驱需要的执行位置，包含尚未获得设备、交接后却可能被调用方挡住的任务。
            if (item is DeviceLease { Node.Previous: { } previous }) pending.Push(previous.Value.Owner);
            // 尚未申请的计划将排在现有队尾。已排队的计划通过自己的申请节点找前驱，不能反向依赖后续申请。
            if (item is ManagedTask { MutexKey: { } key } task && _devices.TryGetValue(key, out var queue)
                && !ReferenceEquals(queue.First!.Value.Owner, task)
                && _edges.GetValueOrDefault(task) is not [DeviceLease, ..])
                pending.Push(queue.Last!.Value.Owner);
            if (item is ManagedTask { NeedsWorker: true } queued && expanded.Add(queued.ExecutorPool)) {
                // 仅有正在等待的业务才可能把执行位置占到依赖解除。每个池最多扫描一次，
                // 并把尚未写入图中的本次调用方算进去，保证先登记哪一段等待都能检测到。
                // 内置队列在等待设备时已经让出名额，Quartz 的分发上下文仍持有原执行位置。
                if (caller is ManagedTask current && current.ExecutorPool == queued.ExecutorPool
                    && (current.ExecutorPool == Pool.Quartz || batch is not [DeviceLease, ..]))
                    pending.Push(current);
                foreach (var (node, dependencies) in _edges)
                    if (node is ManagedTask active && active.ExecutorPool == queued.ExecutorPool
                        && (active.ExecutorPool == Pool.Quartz || dependencies is not [DeviceLease, ..]))
                        pending.Push(active);
            }
            if (_edges.TryGetValue(item, out var children))
                foreach (var child in children) pending.Push(child);
        }
        if (!_edges.TryGetValue(caller, out var targets)) _edges[caller] = targets = [];
        targets.AddRange(batch);
        return new Reservation(this, caller, targets, batch);
    }
}
