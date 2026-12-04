using System.Diagnostics.Metrics;

namespace Scaffold.DependencyInjection.Background;

/// <summary>每个调度队列独立持有一个 Meter；名称固定，scheduler.instance 区分同进程中的多个实例。</summary>
internal sealed class ScheduledMetrics : IDisposable {
    private readonly Meter _meter = new(new MeterOptions("Scaffold.ScheduledTimeWork") {
        Tags = new Dictionary<string, object?> { ["scheduler.instance"] = Guid.NewGuid().ToString("N") }
    });
    internal Histogram<double> Lateness { get; }
    internal Counter<long> Skipped { get; }
    internal Counter<long> Failed { get; }
    internal Counter<long> NotificationsDropped { get; }
    internal Histogram<double> NotificationQueueWait { get; }
    internal Histogram<double> NotificationSlotWait { get; }
    internal Counter<long> ReadRetries { get; }

    /// <summary>注册累计计数、毫秒直方图和按采集请求读取的队列长度；长度不含已出队执行的工作。</summary>
    internal ScheduledMetrics(Func<int> pending) {
        Lateness = _meter.CreateHistogram<double>("schedule.lateness", "ms");
        Skipped = _meter.CreateCounter<long>("schedule.skipped");
        Failed = _meter.CreateCounter<long>("schedule.failed");
        NotificationsDropped = _meter.CreateCounter<long>("schedule.notifications.dropped");
        NotificationQueueWait = _meter.CreateHistogram<double>("schedule.notifications.queue_wait", "ms");
        NotificationSlotWait = _meter.CreateHistogram<double>("schedule.notifications.slot_wait", "ms");
        ReadRetries = _meter.CreateCounter<long>("schedule.read.retries");
        _meter.CreateObservableGauge("schedule.pending", pending);
    }
    public void Dispose() => _meter.Dispose();
}
