namespace Scaffold.DependencyInjection.Background;

/// <summary>跟踪同一模块已提交但尚未结束的定点通知，包含等待通道、等待执行槽和超时后仍未返回的回调。</summary>
public sealed class ScheduledNotificationGroup {
    /// <summary>可选的上级汇总分组。只向上汇报本组通知，不会让本组等待其他模块的通知。</summary>
    private readonly ScheduledNotificationGroup? _parent;

    /// <summary>创建独立的通知分组。</summary>
    public ScheduledNotificationGroup() { }

    /// <summary>创建一个独立排空的子分组，通知入队和真正退出时同时更新上级计数。</summary>
    /// <param name="parent">调用方已有的汇总分组。为空时只记录本组的通知。</param>
    public ScheduledNotificationGroup(ScheduledNotificationGroup? parent) => _parent = parent;

    /// <summary>标识当前仍在执行的通知，避免回调等待自身或同一通知队列。</summary>
    private static readonly AsyncLocal<CallbackScope?> Current = new();

    /// <summary>跟随异步调用链的通知标记。退出时使派生操作继承的旧标记失效。</summary>
    internal sealed class CallbackScope : IDisposable {
        /// <summary>回调是否仍然占用通知执行槽。</summary>
        internal volatile bool Active = true;

        /// <summary>当前业务通知对应的独立分组，退出后清除，防止派生操作一直持有已结束的通知。</summary>
        internal volatile ScheduledNotificationGroup? Group;

        /// <summary>进入本轮通知前的执行上下文。</summary>
        private readonly CallbackScope? _previous = Current.Value;

        /// <summary>仅在真正执行业务通知时进入。</summary>
        /// <param name="group">本次通知在入队前预留的分组，未启用跟踪时为空。</param>
        internal CallbackScope(ScheduledNotificationGroup? group) {
            Group = group;
            Current.Value = this;
        }

        /// <summary>回调退出后恢复上一层标记。</summary>
        public void Dispose() {
            Group = null;
            Active = false;
            Current.Value = _previous;
        }
    }

    /// <summary>正在通知回调内时不能发起需要排空通知队列的操作。</summary>
    public static bool IsInCallback => Current.Value is { Active: true };

    /// <summary>当前通知所属分组，供等待关系检查识别回调来源。离开回调或未指定分组时返回 null。</summary>
    public static ScheduledNotificationGroup? CurrentGroup => Current.Value?.Group;

    /// <summary>保护计数和当前批次的完成信号。</summary>
    private readonly Lock _gate = new();

    /// <summary>已预留但尚未丢弃或实际结束的通知数量。</summary>
    private int _count;

    /// <summary>仅有等待者时创建。当前批次清零后，后续通知使用新的信号。</summary>
    private TaskCompletionSource? _drained;

    /// <summary>调用方应先阻止新通知产生，再获取此任务等待现有通知全部退出。</summary>
    public Task Drained {
        get {
            lock (_gate) return _count == 0 ? Task.CompletedTask :
                (_drained ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
        }
    }

    /// <summary>发布计划完成信号前同步预留通知，避免任务已移除但通知还没有入队的空窗。</summary>
    internal void Reserve() {
        // 逐级更新，每次只持有一把锁，避免不同层次互相等待或深层嵌套导致递归溢出。
        for (var group = this; group is not null; group = group._parent) {
            lock (group._gate) group._count++;
        }
    }

    /// <summary>入队失败、主动丢弃或实际业务回调退出后归还一次预留。</summary>
    internal void Release() {
        for (var group = this; group is not null; group = group._parent) {
            lock (group._gate) {
                if (--group._count != 0) continue;
                group._drained?.TrySetResult();
                group._drained = null;
            }
        }
    }
}
