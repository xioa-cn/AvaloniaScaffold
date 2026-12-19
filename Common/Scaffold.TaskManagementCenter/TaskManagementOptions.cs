namespace Scaffold.TaskManagementCenter;

/// <summary>任务中心的容量与历史保留设置。默认沿用各执行器原有的限制，不额外保留已完成计划。</summary>
/// <remarks>
/// 中心创建时读取 Host 的 TaskManagement 配置节。也可在 AddTaskManagementCenter 之后调用
/// services.Configure&lt;TaskManagementOptions&gt; 覆盖指定项。修改配置文件后需重启应用。
/// 容量包含登记中、等待、运行和取消中的计划。
/// </remarks>
public sealed class TaskManagementOptions {
    /// <summary>根容器的配置节名称。桌面应用从运行目录的 appSettings.json 读取此节。</summary>
    public const string SectionName = "TaskManagement";

    /// <summary>一个 Host 同时容纳的活动计划总数，必须为正数。null 表示不加全局上限。</summary>
    public int? MaxActiveTasks { get; set; }

    /// <summary>每个模块的活动计划上限，必须为正数。取 ID 首个点号前的部分作为模块名，无前缀的 ID 共同计数。null 表示不限制。</summary>
    public int? MaxActiveTasksPerModule { get; set; }

    /// <summary>
    /// 本中心允许同时占用 Quartz 执行位置等待设备的轮次数，跨模块、跨设备合计。
    /// null 表示不限，0 表示设备忙时立即报告分发失败。正数建议小于 Quartz 的实际并发数。
    /// 只限制需要排队的 Interval 和 Cron，能立即取得设备的轮次以及后台、定点任务不占此名额。
    /// </summary>
    public int? MaxQuartzMutexWaiters { get; set; }

    /// <summary>全局活动数从下方达到此值时写一条警告，回落后可再次触发。设为 null 关闭告警。</summary>
    public int? WarningThreshold { get; set; }

    /// <summary>在内存中保留的最近结束计划数，默认 0 表示关闭。启用后会保留异常对象，请根据可用内存设置。</summary>
    public int HistoryCapacity { get; set; }

    /// <summary>本中心所有计划共用的逐轮历史容量，保存最近实际进入业务的轮次。0 关闭，独立于计划历史。</summary>
    public int RunHistoryCapacity { get; set; }

    /// <summary>同一 MutexKey 连续通信失败多少轮后暂停访问设备，正整数。null 默认不开启设备级熔断。</summary>
    public int? DeviceFailureThreshold { get; set; }

    /// <summary>设备熔断后的冷却时间。到期后允许下一轮串行试探，成功清零，通信失败则重新冷却。</summary>
    public TimeSpan DeviceCooldown { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// 请求取消后，等待计划释放 ID 的告警期限，例如 00:00:10 表示十秒。null 关闭。
    /// 超过期限只记录一次警告，仍等待实际业务与资源清理退出，不强行中断设备操作。
    /// </summary>
    public TimeSpan? CancellationWarningAfter { get; set; }

    /// <summary>
    /// 默认开启。StopModuleAsync 会等待内置定点执行器中本模块的失败、跳过通知真正退出。
    /// 关闭后仅等待业务计划，模块应自行保证通知不会再访问已释放的设备。
    /// </summary>
    public bool DrainNotificationsOnModuleStop { get; set; } = true;
}
