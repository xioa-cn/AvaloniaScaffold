using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace Scaffold.TaskManagementCenter;

/// <summary>每个订阅者有独立的有界缓冲。发布端只写快照，不在调度线程上执行订阅者代码。</summary>
internal sealed class TaskChanges {
    /// <summary>串行化订阅、退订与写入，锁内不等待消费者。</summary>
    private readonly Lock _gate = new();

    /// <summary>只保存仍在枚举的订阅。空闲页面不会积压无限量的历史快照。</summary>
    private readonly HashSet<ChannelWriter<TaskSnapshot>> _writers = [];

    /// <summary>Host 停止后，已有订阅读完剩余消息退出，新订阅直接结束。</summary>
    private bool _closed;

    /// <summary>无订阅时让高频任务直接跳过广播，不与其他任务争用订阅锁。</summary>
    private volatile bool _hasReaders;

    /// <summary>从第一次 MoveNextAsync 开始订阅，取消或退出枚举时解除注册。</summary>
    /// <param name="token">订阅者自己的生命周期令牌。</param>
    /// <returns>从登记订阅后产生的快照流。</returns>
    internal async IAsyncEnumerable<TaskSnapshot> ReadAsync([EnumeratorCancellation] CancellationToken token) {
        var channel = Channel.CreateBounded<TaskSnapshot>(new BoundedChannelOptions(128) {
            SingleReader = true, AllowSynchronousContinuations = false, FullMode = BoundedChannelFullMode.DropOldest
        });
        lock (_gate) {
            if (_closed) yield break;
            _writers.Add(channel.Writer);
            _hasReaders = true;
        }
        try {
            await foreach (var snapshot in channel.Reader.ReadAllAsync(token).ConfigureAwait(false)) {
                token.ThrowIfCancellationRequested();
                yield return snapshot;
            }
        } finally {
            lock (_gate) {
                _writers.Remove(channel.Writer);
                _hasReaders = _writers.Count != 0;
            }
        }
    }

    /// <summary>发布变化。定点规则中的业务通知委托不会被订阅缓冲长期持有。</summary>
    /// <param name="snapshot">当前状态锁或活动表锁内确定的不可变快照。</param>
    internal void Publish(TaskSnapshot snapshot) {
        if (!_hasReaders) return;
        lock (_gate) {
            if (_writers.Count == 0) return;
            var schedule = ManagedTask.WithoutCallbacks(snapshot.Schedule);
            if (!ReferenceEquals(schedule, snapshot.Schedule)) snapshot = snapshot with { Schedule = schedule };
            foreach (var writer in _writers) writer.TryWrite(snapshot);
        }
    }

    /// <summary>通知所有订阅结束，无需等待 UI 线程处理积压的数据。</summary>
    internal void Complete() {
        lock (_gate) {
            _closed = true;
            _hasReaders = false;
            foreach (var writer in _writers) writer.TryComplete();
            _writers.Clear();
        }
    }
}
