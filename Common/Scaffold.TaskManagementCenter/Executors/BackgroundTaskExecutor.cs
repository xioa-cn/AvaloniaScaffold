using Scaffold.DependencyInjection.Background;

namespace Scaffold.TaskManagementCenter;

/// <summary>将 Background 计划提交给 Host 的串行优先级队列，并为本次登记绑定暂停和恢复入口。</summary>
/// <param name="queue">与登记表识别串行等待时使用的同一个后台队列。</param>
internal sealed class BackgroundTaskExecutor(IBackgroundWorkQueue queue) {
    /// <summary>同步提交并保留队列返回的原始任务，队列按该任务的实例定位待执行项。</summary>
    /// <param name="entry">占用业务 ID 的句柄，提供工作入口与计划级取消令牌。</param>
    /// <param name="rule">指定本次入队优先级的后台规则。</param>
    /// <returns>本次工作执行、取消或失败时结束的任务。登记阶段无需等待它完成。</returns>
    internal Task Register(ManagedTask entry, TaskSchedule.Background rule) {
        var lifetime = queue.EnqueueAsync(entry.QueueWork, rule.Priority, cancellationToken: entry.Token);
        entry.AttachQueue(queue, lifetime);
        return lifetime;
    }
}
