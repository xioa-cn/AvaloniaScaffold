namespace Scaffold.DependencyInjection.Background;

public enum WorkPriority { High = 0, Normal = 1, Low = 2 }

public interface IBackgroundWorkQueue {
    Task EnqueueAsync(Func<CancellationToken, Task> work, WorkPriority priority = WorkPriority.Normal,
        bool cancelOnStop = true, CancellationToken cancellationToken = default);
}

internal sealed class BackgroundWorkQueue(int capacity) : IBackgroundWorkQueue {
    internal sealed record WorkItem(Func<CancellationToken, Task> Run, TaskCompletionSource Completion, bool CancelOnStop, CancellationToken Token) {
        internal CancellationTokenRegistration Registration;
    }

    private readonly LinkedList<WorkItem>[] _buckets = [new(), new(), new()];
    private readonly Lock _gate = new();
    private TaskCompletionSource? _idleWorker;
    private int _pendingCount;
    private bool _closed;

    public Task EnqueueAsync(Func<CancellationToken, Task> work, WorkPriority priority = WorkPriority.Normal,
        bool cancelOnStop = true, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(work);
        if (!Enum.IsDefined(priority)) throw new ArgumentOutOfRangeException(nameof(priority));
        lock (_gate) {
            if (_closed) throw new InvalidOperationException("后台任务队列已停止接收任务。");
            if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
            if (_pendingCount >= capacity) throw new InvalidOperationException($"后台任务队列已满（{capacity}）。");
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var item = new WorkItem(work, completion, cancelOnStop, cancellationToken);
            var node = _buckets[(int)priority].AddLast(item);
            _pendingCount++;
            if (cancellationToken.CanBeCanceled)
                item.Registration = cancellationToken.Register(() => CancelPending(node));
            WakeWorker();
            return completion.Task;
        }
    }

    private void CancelPending(LinkedListNode<WorkItem> node) {
        lock (_gate) {
            if (node.List is not { } bucket) return;
            bucket.Remove(node);
            _pendingCount--;
            node.Value.Completion.TrySetCanceled(node.Value.Token);
        }
    }

    private WorkItem? TakeNext() {
        foreach (var bucket in _buckets) {
            if (bucket.First is not { } node) continue;
            bucket.RemoveFirst();
            _pendingCount--;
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
            while (TakeNext() is { } item) {
                item.Completion.TrySetCanceled();
            }
            WakeWorker();
        }
    }

    private void WakeWorker() {
        _idleWorker?.TrySetResult();
        _idleWorker = null;
    }
}
