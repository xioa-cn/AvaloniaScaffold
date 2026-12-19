using Microsoft.Extensions.Logging;
using Quartz;
using Scaffold.DependencyInjection.Background;

namespace Scaffold.TaskManagementCenter;

/// <summary>管理一个 Host 内的活动登记、模块入口及完成记录。执行器只持有本次登记的句柄。</summary>
/// <param name="limits">中心启动时校验过的容量、通知排空及历史设置。</param>
/// <param name="clock">传给每个句柄的时钟，统一登记时间与运行时间的来源。</param>
/// <param name="logger">与中心共享的日志分类，用于容量告警及句柄运行日志。</param>
/// <param name="background">用于识别同一个串行队列的实例，创建句柄时就要提供，以覆盖立即执行的情况。</param>
internal sealed class TaskRegistry(TaskManagementOptions limits, TimeProvider clock, ILogger logger,
    IBackgroundWorkQueue background) {
    /// <summary>业务 ID 到本次登记句柄的映射，按大小写精确匹配。从登记占位到收尾移除期间，同一 ID 无法重复使用。</summary>
    private readonly Dictionary<string, ManagedTask> _active = new(StringComparer.Ordinal);

    /// <summary>本 Host 的任务变化订阅。与调度执行分离，慢界面不会阻塞业务。</summary>
    private readonly TaskChanges _changes = new();

    /// <summary>同一中心共用一张等待图，在设备入队时原子检查循环依赖和 Quartz 等待名额。</summary>
    private readonly TaskWaitGraph _waits = new(limits, clock);

    /// <summary>根容器配置的容量策略。未设上限时不增加原有队列的登记限制。</summary>
    private readonly TaskManagementOptions _limits = limits;

    /// <summary>固定启动时的模块限额，确保登记与释放时始终成对增减模块计数。</summary>
    private readonly int? _moduleLimit = limits.MaxActiveTasksPerModule;

    /// <summary>启用模块容量时记录各模块的占位数。最后一个计划退出时移除对应计数，空字符串代表无模块前缀。</summary>
    private readonly Dictionary<string, int> _moduleCounts = new(StringComparer.Ordinal);

    /// <summary>已明确要求停止的模块。与活动表共用锁，停止时关闭登记入口和选取旧句柄必须原子完成。</summary>
    private readonly HashSet<string> _stoppedModules = new(StringComparer.Ordinal);

    /// <summary>按模块保留仍可能产生通知或尚未排空的登记。最后一个回调退出后移除，不依赖活动 ID 和历史容量。</summary>
    private readonly Dictionary<string, HashSet<ScheduledNotificationGroup>> _notifications = new(StringComparer.Ordinal);

    /// <summary>按完成顺序保留有限数量的最终快照。与活动表一起在锁内更新，仅保留已经清除回调的结果。</summary>
    private readonly TaskHistory _history = new(limits.HistoryCapacity, limits.RunHistoryCapacity);

    /// <summary>保护活动表和停止标记。只在锁内完成查找、占位、移除或复制，调用执行器和等待业务都在锁外进行。</summary>
    private readonly Lock _gate = new();

    /// <summary>Host 开始停止后置为 true。与复制活动表在同一临界区完成，防止新计划遗漏停机通知。</summary>
    private bool _stopping;

    /// <summary>查询当前占用指定 ID 的登记，包括排队中、执行中和取消中的计划。</summary>
    /// <param name="id">登记时传入的完整业务 ID，区分大小写。</param>
    /// <returns>匹配的活动句柄。尚未登记或已经移出活动表时返回 null。</returns>
    internal ManagedTask? Find(string id) {
        lock (_gate) return _active.GetValueOrDefault(id);
    }

    /// <summary>复制活动表中各个计划的当前快照，调用方枚举列表时无需持有中心的锁。</summary>
    /// <returns>本次查询取得的快照数组。各任务可以在查询期间独立更新自身状态。</returns>
    internal IReadOnlyList<TaskSnapshot> GetActive() {
        lock (_gate) return _active.Values.Select(task => task.Snapshot).ToArray();
    }

    /// <summary>在活动表稳定时单次汇总快照，避免看板每次刷新都先复制整个活动列表。</summary>
    /// <param name="moduleName">只统计任务 ID 首段与此名称完全相同的计划，null 汇总全部计划。</param>
    /// <returns>只含各类计数的总览，离开锁后不会继续读取活动表。</returns>
    internal TaskOverview GetOverview(string? moduleName) {
        lock (_gate) return TaskOverview.Create(_active.Values.Select(static task => task.Snapshot), moduleName);
    }

    /// <summary>为每个订阅者提供独立的有界快照流。</summary>
    /// <param name="cancellationToken">仅取消本次订阅，不影响任何任务。</param>
    /// <returns>从开始枚举后发布的状态变化，Host 停止时结束。</returns>
    internal IAsyncEnumerable<TaskSnapshot> WatchAsync(CancellationToken cancellationToken) =>
        _changes.ReadAsync(cancellationToken);

    /// <summary>复制最近结束的任务快照，不影响正在执行或重新登记的同名任务。</summary>
    /// <returns>按结束时间从新到旧排列的历史列表，未开启时返回空数组。</returns>
    internal IReadOnlyList<TaskSnapshot> GetHistory() {
        lock (_gate) return _history.GetRecent();
    }

    /// <summary>逐轮历史有独立的锁，无需阻塞新任务登记。</summary>
    internal IReadOnlyList<TaskRunRecord> GetRunHistory() => _history.GetRuns();

    /// <summary>从等待图读取设备占用和熔断状态，不需要获取各个业务句柄的锁。</summary>
    internal IReadOnlyList<DeviceSnapshot> GetDevices() => _waits.GetDevices();

    /// <summary>确认原计划及其通知都已退出后，重新开放模块登记。</summary>
    /// <param name="moduleName">需要重新启用的模块名，不含点号。</param>
    /// <returns>由关闭切换到开放时返回 true，原本已开放时返回 false。</returns>
    internal bool StartModule(string moduleName) {
        var prefix = ModulePrefix(moduleName);
        lock (_gate) {
            if (_stopping) throw new InvalidOperationException("任务中心已停止接收任务。");
            if (!_stoppedModules.Contains(moduleName)) return false;
            if (_active.Keys.Any(id => id.StartsWith(prefix, StringComparison.Ordinal)))
                throw new InvalidOperationException($"模块“{moduleName}”仍有任务未退出，不能重新开放登记。");
            if (_notifications.TryGetValue(moduleName, out var groups) && groups.Any(group => !group.Drained.IsCompleted))
                throw new InvalidOperationException($"模块“{moduleName}”仍有定点通知未退出，不能重新开放登记。");
            return _stoppedModules.Remove(moduleName);
        }
    }

    /// <summary>校验模块名并补齐分隔符，避免相似名称的模块互相影响。</summary>
    /// <param name="moduleName">业务 ID 的第一段。</param>
    /// <returns>用于精确匹配模块任务的前缀。</returns>
    private static string ModulePrefix(string moduleName) {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);
        if (moduleName.Contains('.')) throw new ArgumentException("模块名不能包含点号。", nameof(moduleName));
        return moduleName + ".";
    }

    /// <summary>批量取消与停用共用选取和等待流程。锁内只读取内部完成信号，不触发业务取消回调。</summary>
    /// <param name="moduleName">需要停止的模块名。</param>
    /// <param name="closeRegistration">为 true 时同时拒绝后续登记，为 false 时只取消当前批次。</param>
    /// <param name="cancellationToken">开始后只控制调用方的等待，不撤销停止请求。</param>
    /// <returns>本批句柄的最终快照。</returns>
    internal async Task<IReadOnlyList<TaskSnapshot>> CancelModuleAsync(string moduleName, bool closeRegistration,
        CancellationToken cancellationToken) {
        var prefix = ModulePrefix(moduleName);
        cancellationToken.ThrowIfCancellationRequested();
        ManagedTask[] tasks;
        Task<TaskSnapshot>[] completions;
        IDisposable? dependency;
        ScheduledNotificationGroup[] notifications;
        lock (_gate) {
            notifications = closeRegistration && _notifications.TryGetValue(moduleName, out var groups) ? [.. groups] : [];
            if (notifications.Length != 0 && ScheduledNotificationGroup.IsInCallback)
                throw new InvalidOperationException("不能在定点通知回调内等待通知队列排空，请从模块退出流程调用。");
            tasks = _active.Where(pair => pair.Key.StartsWith(prefix, StringComparison.Ordinal))
                .Select(pair => pair.Value).ToArray();
            // 先检查整批能否等待，禁止自等待时不能留下已关闭的模块或部分取消的计划。
            completions = tasks.Select(task => task.Completion).ToArray();
            dependency = _waits.Reserve(tasks, notifications);
            if (closeRegistration) _stoppedModules.Add(moduleName);
        }
        using (dependency) {
            foreach (var task in tasks) task.Cancel();
            var results = await Task.WhenAll(completions).WaitAsync(cancellationToken).ConfigureAwait(false);
            // 所有计划都已退出才读取排空信号，覆盖停止期间从业务异常产生的最后一条通知。
            if (notifications.Length != 0)
                await Task.WhenAll(notifications.Select(group => group.Drained)).WaitAsync(cancellationToken).ConfigureAwait(false);
            return results;
        }
    }

    /// <summary>只为启用了通知的定点计划创建独立分组。调用时已持有活动表锁，业务规则本身不保留分组。</summary>
    /// <param name="module">任务 ID 的模块前缀。</param>
    /// <param name="schedule">即将交给执行器的计划。</param>
    /// <returns>分配给本次登记的通知跟踪器。不需要排空时为空。</returns>
    private ScheduledNotificationGroup? TrackNotifications(string? module, TaskSchedule schedule) {
        if (!_limits.DrainNotificationsOnModuleStop || module is null) return null;
        if (!ScheduledTaskExecutor.HasNotifications(schedule)) return null;
        if (!_notifications.TryGetValue(module, out var groups)) _notifications[module] = groups = [];
        // 内部分组只跟踪这次登记，调用方自己的分组可以同时汇总来自多个模块的通知。
        var group = new ScheduledNotificationGroup(schedule switch {
            TaskSchedule.Once once => once.Options?.NotificationGroup,
            TaskSchedule.Daily daily => daily.Options?.NotificationGroup,
            _ => null
        });
        groups.Add(group);
        return group;
    }

    /// <summary>任务结束后独立等待通知退出，绝不延迟普通句柄的完成或 ID 复用。</summary>
    /// <param name="module">原计划所属模块。</param>
    /// <param name="group">本次登记的通知组，不能误移除复用业务 ID 的新登记。</param>
    /// <returns>最后一条通知结束且分组已移除。</returns>
    private async Task ReleaseNotificationsAsync(string module, ScheduledNotificationGroup group) {
        await group.Drained.ConfigureAwait(false);
        _waits.Exit(group);
        lock (_gate) {
            var groups = _notifications[module];
            groups.Remove(group);
            if (groups.Count == 0) _notifications.Remove(module);
        }
    }

    /// <summary>原子检查登记条件并预留 ID、模块容量和通知组。立即触发的 Quartz 作业可在提交时找到句柄。</summary>
    /// <param name="id">已校验的完整业务 ID，大小写敏感。</param>
    /// <param name="schedule">合并执行选项后实际生效的计划。</param>
    /// <param name="work">仅由本次登记持有的业务入口，首个参数只在 Quartz 触发时有值。</param>
    /// <param name="cancellationToken">调用方控制整条计划的令牌，登记结束后仍然有效。</param>
    /// <returns>本次登记及其可选的通知组。无论执行器是否接受，都应在收尾时成对调用 Release。</returns>
    internal (ManagedTask Entry, ScheduledNotificationGroup? Notifications) Reserve(string id, TaskSchedule schedule,
        Func<IJobExecutionContext?, CancellationToken, Task> work, CancellationToken cancellationToken) {
        ManagedTask entry;
        var moduleName = TaskSnapshot.ModuleOf(id);
        var module = _moduleLimit.HasValue ? moduleName ?? "" : null;
        ScheduledNotificationGroup? notifications;
        int activeCount;
        lock (_gate) {
            if (_stopping) throw new InvalidOperationException("任务中心已停止接收任务。");
            if (moduleName is { } name && _stoppedModules.Contains(name))
                throw new InvalidOperationException($"模块“{name}”已停止接收任务。");
            if (_active.ContainsKey(id)) throw new InvalidOperationException($"任务“{id}”已登记。");
            if (_active.Count >= _limits.MaxActiveTasks)
                throw new InvalidOperationException($"任务中心已达到活动计划上限 {_limits.MaxActiveTasks}。");
            if (module is not null && _moduleCounts.GetValueOrDefault(module) >= _moduleLimit)
                throw new InvalidOperationException($"任务“{id}”所属模块已达到活动计划上限 {_moduleLimit}。");
            entry = new ManagedTask(id, schedule, work, clock, cancellationToken, logger, background,
                _limits.CancellationWarningAfter, _changes, _waits, _history);
            _active.Add(id, entry);
            notifications = TrackNotifications(moduleName, schedule);
            _changes.Publish(entry.Snapshot);
            if (module is not null) _moduleCounts[module] = _moduleCounts.GetValueOrDefault(module) + 1;
            activeCount = _active.Count;
        }

        // 外部日志提供程序可能耗时，退出临界区后再通知。
        if (activeCount == _limits.WarningThreshold) TaskLog.CapacityReached(logger, activeCount);
        return (entry, notifications);
    }

    /// <summary>归还本次占用的容量。最终快照与移除操作在同一把锁内发布，防止同名新任务的消息先到。</summary>
    /// <param name="entry">已经清除业务回调并确定最终状态的原始句柄。</param>
    /// <param name="notifications">本次登记预留的通知组。尚未返回的通知会继续参与模块停止等待。</param>
    /// <param name="accepted">仅执行器已接受的任务进入历史，提交失败的登记只回滚占位。</param>
    internal void Release(ManagedTask entry, ScheduledNotificationGroup? notifications, bool accepted) {
        var final = entry.Snapshot;
        var module = final.ModuleName;
        lock (_gate) {
            if (!_active.TryGetValue(final.Id, out var current) || !ReferenceEquals(current, entry)) return;
            _active.Remove(final.Id);
            _changes.Publish(final);
            if (_moduleLimit.HasValue) {
                var key = module ?? "";
                if (--_moduleCounts[key] == 0) _moduleCounts.Remove(key);
            }
            if (accepted) _history.Add(final);
        }
        // 分组仍留在模块表中。即使在这里发生模块停止，也能等到本次登记的最后一条通知。
        if (notifications is not null) _ = ReleaseNotificationsAsync(module!, notifications);
    }

    /// <summary>停止接收新计划，向所有活动计划发出取消请求，再统一等待它们退出。</summary>
    /// <param name="cancellationToken">Host 的停机等待期限。到期后中止等待，已经发出的业务取消请求仍然有效。</param>
    /// <returns>所有活动句柄完成收尾后返回。</returns>
    /// <exception cref="OperationCanceledException">等待业务退出时 Host 的停机期限已到。</exception>
    internal async Task StopAsync(CancellationToken cancellationToken) {
        ManagedTask[] tasks;
        lock (_gate) {
            _stopping = true;
            tasks = _active.Values.ToArray();
        }
        // 先全部通知，再等待退出，避免第一个慢任务阻止其他任务接收取消信号。
        foreach (var task in tasks) task.Cancel();
        try {
            await Task.WhenAll(tasks.Select(task => task.Completion)).WaitAsync(cancellationToken).ConfigureAwait(false);
        } finally { _changes.Complete(); }
    }
}
