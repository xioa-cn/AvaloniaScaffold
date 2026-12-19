namespace Scaffold.DependencyInjection.Background;

/// <summary>等待项索引。除指标快照 Count 外，访问活动索引必须持有队列锁；关闭后可独占遍历摘下的索引。</summary>
internal sealed class ScheduledPlanIndex {
    // 用不可变快照作排序键，不让下一轮 SetNext 对 Plan.Due 的修改影响树的顺序。
    internal sealed record Entry(DateTimeOffset Due, long Sequence, ScheduledPlan Plan);

    private readonly SortedSet<Entry> _entries = new(Comparer<Entry>.Create((left, right) => {
        var byDue = left.Due.CompareTo(right.Due);
        return byDue != 0 ? byDue : left.Sequence.CompareTo(right.Sequence);
    }));
    private int _count;
    // 指标监听器无需持有队列锁；此值只供观测，不能据此断定下一次取项一定成功。
    internal int Count => Volatile.Read(ref _count);
    internal Entry? Next => _entries.Min;

    /// <summary>按到期时刻、登记序号插入；相同键意味着重复登记，不允许静默覆盖。</summary>
    internal Entry Add(ScheduledPlan plan) {
        var entry = new Entry(plan.Due, plan.Sequence, plan);
        Add(entry);
        return entry;
    }

    /// <summary>恢复暂停的等待项时复用不可变排序键，保留本轮取消登记捕获的原始引用。</summary>
    /// <param name="entry">本轮计划初次入队时生成的快照。</param>
    internal void Add(Entry entry) {
        if (!_entries.Add(entry)) throw new InvalidOperationException("定点任务已在队列中。");
        Volatile.Write(ref _count, _entries.Count);
    }

    /// <summary>按本轮快照的比较键删除；返回 false 表示它已经不在等待队列中。</summary>
    internal bool Remove(Entry entry) {
        if (!_entries.Remove(entry)) return false;
        Volatile.Write(ref _count, _entries.Count);
        return true;
    }

    internal IEnumerable<ScheduledPlan> Plans() => _entries.Select(entry => entry.Plan);
}
