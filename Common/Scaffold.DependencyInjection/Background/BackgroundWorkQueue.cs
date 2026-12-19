namespace Scaffold.DependencyInjection.Background;

public enum WorkPriority { High = 0, Normal = 1, Low = 2 }

/// <summary>按登记返回的原任务定位等待项。队列暂停不占用工作线程，也不改变完成信号。</summary>
public interface IWorkPauseControl {
    /// <summary>暂停或恢复仍在排队的工作。已被执行器取走的任务不会被打断。</summary>
    /// <param name="lifetime">最初登记时队列返回的完成任务，不传 WaitAsync 包装后的任务。</param>
    /// <param name="paused">true 暂停，false 恢复。</param>
    /// <returns>成功切换时为 true。重复操作、已出队或自定义队列不支持时返回 false。</returns>
    bool TrySetPaused(Task lifetime, bool paused) => false;
}

public interface IBackgroundWorkQueue : IWorkPauseControl {
    Task EnqueueAsync(Func<CancellationToken, Task> work, WorkPriority priority = WorkPriority.Normal,
        bool cancelOnStop = true, CancellationToken cancellationToken = default);
}

internal sealed class BackgroundWorkQueue(int capacity) : IBackgroundWorkQueue {
    /// <summary>后台任务串行执行业务，等待外部设备期间仍计入队列容量。</summary>
    internal WorkDispatch Dispatch { get; } = new(1);

    internal sealed record WorkItem(Func<CancellationToken, Task> Run, TaskCompletionSource Completion, bool CancelOnStop, CancellationToken Token) {
        internal CancellationTokenRegistration Registration;
    }

    private readonly LinkedList<WorkItem>[] _buckets = [new(), new(), new()];
    private readonly Lock _gate = new();
    private TaskCompletionSource? _idleWorker;
    /// <summary>未出队的任务和原始优先级。暂停时节点暂时离开链表，仍保留容量和取消登记。</summary>
    private readonly Dictionary<Task, (LinkedListNode<WorkItem> Node, WorkPriority Priority)> _pending = new();
    private bool _closed;

    public Task EnqueueAsync(Func<CancellationToken, Task> work, WorkPriority priority = WorkPriority.Normal,
        bool cancelOnStop = true, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(work);
        if (!Enum.IsDefined(priority)) throw new ArgumentOutOfRangeException(nameof(priority));
        lock (_gate) {
            if (_closed) throw new InvalidOperationException("后台任务队列已停止接收任务。");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            if (_pending.Count + Dispatch.PendingCount >= capacity) throw new InvalidOperationException($"后台任务队列已满（{capacity}）。");
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var item = new WorkItem(work, completion, cancelOnStop, cancellationToken);
            var node = _buckets[(int)priority].AddLast(item);
            _pending.Add(completion.Task, (node, priority));
            if (cancellationToken.CanBeCanceled)
                item.Registration = cancellationToken.Register(() => CancelPending(node));
            WakeWorker();
            return completion.Task;
        }
    }

    /// <inheritdoc/>
    public bool TrySetPaused(Task lifetime, bool paused) {
        lock (_gate) {
            if (_closed || !_pending.TryGetValue(lifetime, out var item)) return false;
            var bucket = item.Node.List;
            if (paused == (bucket is null)) return false;
            if (paused) bucket!.Remove(item.Node);
            else {
                // 恢复时放到原优先级尾部，避免越过暂停期间已在等待的同级工作。
                _buckets[(int)item.Priority].AddLast(item.Node);
                WakeWorker();
            }
            return true;
        }
    }

    private void CancelPending(LinkedListNode<WorkItem> node) {
        lock (_gate) {
            if (!_pending.Remove(node.Value.Completion.Task)) return;
            node.List?.Remove(node);
            node.Value.Completion.TrySetCanceled(node.Value.Token);
        }
    }

    private WorkItem? TakeNext() {
        foreach (var bucket in _buckets) {
            if (bucket.First is not { } node) continue;
            bucket.RemoveFirst();
            _pending.Remove(node.Value.Completion.Task);
            node.Value.Registration.Unregister();
            return node.Value;
        }
        return null;
    }

    internal async ValueTask<WorkItem?> DequeueAsync(CancellationToken stoppingToken) {
        while (!stoppingToken.IsCancellationRequested) {
            Task wake;
            lock (_gate) {
                if (_closed) return null;
                if (TakeNext() is { } item) return item;
                _idleWorker ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
                wake = _idleWorker.Task;
            }
            await wake.WaitAsync(stoppingToken).ConfigureAwait(false);
        }
        return null;
    }

    internal void Close() {
        lock (_gate) {
            if (_closed) return;
            _closed = true;
            foreach (var pending in _pending.Values) {
                var item = pending.Node.Value;
                item.Registration.Unregister();
                item.Completion.TrySetCanceled();
            }
            _pending.Clear();
            foreach (var bucket in _buckets) bucket.Clear();
            WakeWorker();
        }
    }

    private void WakeWorker() {
        _idleWorker?.TrySetResult();
        _idleWorker = null;
    }
}
