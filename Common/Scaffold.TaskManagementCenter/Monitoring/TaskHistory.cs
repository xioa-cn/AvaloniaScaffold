namespace Scaffold.TaskManagementCenter;

/// <summary>按收尾顺序保留最近的计划结果。由 TaskRegistry 在活动表锁内读写，保证移除和归档同步完成。</summary>
/// <param name="capacity">允许保留的最终快照数。为零时不保存历史，也不会为历史预分配元素空间。</param>
/// <param name="runCapacity">独立保存的实际业务轮次数，0 时不创建轮次记录。</param>
internal sealed class TaskHistory(int capacity, int runCapacity) {
    /// <summary>多个执行器直接写入轮次记录，单独同步，不反向获取登记表或句柄锁。</summary>
    private readonly Lock _runGate = new();

    /// <summary>所有计划的业务轮次共用一个有界队列。</summary>
    private readonly Queue<TaskRunRecord> _runs = new();

    /// <summary>只在真实业务结束后记录，失败与协作取消同时出现时保留失败。</summary>
    /// <param name="item">本轮已更新结束时刻的快照。</param>
    /// <param name="failure">本轮的实际异常，成功时不能沿用历史 LastError。</param>
    /// <param name="cancelled">业务结束时是否已收到取消请求。</param>
    /// <param name="retries">本轮新增的尝试次数。</param>
    internal void AddRun(TaskSnapshot item, Exception? failure, bool cancelled, long retries) {
        if (runCapacity == 0) return;
        var state = failure is not null ? ScheduledTaskState.Failed
            : cancelled ? ScheduledTaskState.Cancelled : ScheduledTaskState.Succeeded;
        var record = new TaskRunRecord(item.Id, item.RegistrationId!, item.RunCount, state, item.LastStartedAt!.Value,
            item.LastFinishedAt!.Value, item.LastDuration!.Value, item.LastMutexWait, item.LastStartDelay, retries, failure?.GetType().Name);
        lock (_runGate) {
            if (_runs.Count == runCapacity) _runs.Dequeue();
            _runs.Enqueue(record);
        }
    }

    /// <summary>倒序复制已结束的轮次，供查询方独立枚举。</summary>
    internal IReadOnlyList<TaskRunRecord> GetRuns() {
        lock (_runGate) return _runs.Reverse().ToArray();
    }

    /// <summary>队首是最早结束的登记。同名 ID 的不同登记分别保留，查询时可以用 RegistrationId 区分。</summary>
    private readonly Queue<TaskSnapshot> _completed = new();

    /// <summary>保存一次已接受的登记结果。达到容量后先淘汰最早一项，释放其异常等引用。</summary>
    /// <param name="final">句柄收尾时已清除工作通知委托的不可变快照。</param>
    internal void Add(TaskSnapshot final) {
        if (capacity == 0) return;
        if (_completed.Count == capacity) _completed.Dequeue();
        _completed.Enqueue(final);
    }

    /// <summary>复制当前历史，离开活动表锁后调用方可安全枚举。</summary>
    /// <returns>最近结束的登记在前。禁用历史或还没有计划结束时返回空数组。</returns>
    internal IReadOnlyList<TaskSnapshot> GetRecent() => _completed.Reverse().ToArray();
}
