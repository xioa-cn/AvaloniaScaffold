using System.Runtime.CompilerServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Quartz;
using Scaffold.DependencyInjection.Background;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.DependencyInjection.Shared;
using Scaffold.TaskManagementCenter;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("请运行 Native AOT 发布产物。");

var host = new ServiceCollection()
    .AddScoped<ReportJob>()
    .AddBackgroundWork()
    .AddScaffoldQuartz()
    .AddScheduledTimeWork(4, 4, NotificationBufferMode.BoundedDropWrite)
    .AddSingleton<IConfiguration>(_ => new ConfigurationBuilder()
        .AddJsonStream(new MemoryStream("""
            {"TaskManagement":{"MaxActiveTasks":null,"MaxQuartzMutexWaiters":0,"HistoryCapacity":1,
             "RunHistoryCapacity":2,"DeviceFailureThreshold":1,"DeviceCooldown":"00:00:30","CancellationWarningAfter":"00:00:10"}}
            """u8.ToArray()))
        .Build())
    .AddTaskManagementCenter()
    .AddSharedService()
    .BuildHostAndOpenChild();
await using var lifetime = (IAsyncDisposable)host;
using var context = host.Services.EnterHostContext();
await host.StartAsync();
try {
    var child = new ServiceCollection().BuildChildServiceProvider("AotCheck");
    var center = child.GetRequiredService<ITaskManagementCenter>();
    if (!ReferenceEquals(center, host.Services.GetRequiredService<ITaskManagementCenter>()))
        throw new InvalidOperationException("模块没有共享根容器的任务中心。");

    // 同一个委托依次交给三个实际运行的执行器，无需启动桌面界面。
    async Task Run(string id, TaskSchedule schedule, int count) {
        var calls = 0;
        var task = await center.ScheduleAsync(id, schedule, token => {
            token.ThrowIfCancellationRequested();
            Interlocked.Increment(ref calls);
            return Task.CompletedTask;
        });
        var result = await task.Completion.WaitAsync(TimeSpan.FromSeconds(10));
        if (result.State != ScheduledTaskState.Succeeded || calls != count)
            throw new InvalidOperationException(id, result.LastError);
        Console.WriteLine($"PASS {id} {calls}");
    }

    await Run("background", new TaskSchedule.Background(), 1);
    await Run("once", new TaskSchedule.Once(DateTimeOffset.UtcNow), 1);
    if (center.GetHistory() is not [{ Id: "once" }])
        throw new InvalidOperationException("TaskManagement 配置未生效，应只保留最近一个计划。");
    Console.WriteLine("PASS TaskManagement configuration");
    var attempts = 0;
    var retry = await center.ScheduleAsync("Aot.Read", new TaskSchedule.Background {
        MutexKey = "PLC.Line01",
        Retry = new TaskRetryPolicy(1, TimeSpan.FromMilliseconds(20))
    }, _ => {
        if (center.GetOverview("Aot").Running != 1) throw new InvalidOperationException("运行总览未统计当前轮次。");
        if (++attempts == 1) throw new IOException("模拟临时通信错误");
        return Task.CompletedTask;
    });
    if (await retry.Completion.WaitAsync(TimeSpan.FromSeconds(10)) is not
        { State: ScheduledTaskState.Succeeded, RunCount: 1, RetryCount: 1, FailureCount: 0 })
        throw new InvalidOperationException("设备互斥或单轮重试异常。");
    Console.WriteLine("PASS device mutex, retry and overview");
    if (center.GetRunHistory() is not [{ Id: "Aot.Read", Retries: 1, MutexWait: not null }, { Id: "once", StartDelay: not null }])
        throw new InvalidOperationException("逐轮历史或时间指标异常。");
    var broken = new TaskSchedule.Background { MutexKey = "PLC.Offline" };
    var fault = await center.ScheduleAsync("Aot.Fault", broken, _ => throw new IOException("模拟通信故障"));
    await fault.Completion.WaitAsync(TimeSpan.FromSeconds(10));
    var denied = await center.ScheduleAsync("Other.Denied", broken, _ => Task.CompletedTask);
    if (await denied.Completion.WaitAsync(TimeSpan.FromSeconds(10)) is not { RunCount: 0, DispatchFailureCount: 1 }
        || center.GetDevices() is not [{ MutexKey: "PLC.Offline", BlockedUntil: not null }])
        throw new InvalidOperationException("设备熔断未生效。");
    Console.WriteLine("PASS device circuit and run history");
    // 在原生发布产物中验证队列可识别资源申请委托，设备忙时不会堵住串行消费者。
    var occupied = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var owner = await center.ScheduleAsync("Aot.Owner", new TaskSchedule.Once(DateTimeOffset.UtcNow) {
        MutexKey = "PLC.Line01"
    }, token => { occupied.SetResult(); return Task.Delay(Timeout.Infinite, token); });
    try {
        await occupied.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var blocked = await center.ScheduleAsync("Aot.Blocked", new TaskSchedule.Background {
            MutexKey = "PLC.Line01"
        }, _ => throw new InvalidOperationException("取消前不应取得设备。"));
        await Run("Aot.Free", new TaskSchedule.Background { MutexKey = "PLC.Line02" }, 1);
        if (!blocked.Snapshot.IsWaitingForMutex) throw new InvalidOperationException("后台设备等待状态异常。");
        var port = center.GetDevices().Single(d => d.MutexKey == "PLC.Line01");
        if (port is not { OwnerId: "Aot.Owner", Waiters: [{ Id: "Aot.Blocked" }] })
            throw new InvalidOperationException("设备持有者或队列异常。");
        var late = await center.ScheduleAsync("Aot.Late", new TaskSchedule.Once(DateTimeOffset.UtcNow,
            new OnceWorkOptions(TimeSpan.FromMilliseconds(250)) { ExpireWhileWaiting = true }) {
            MutexKey = "PLC.Line01"
        }, _ => throw new InvalidOperationException("不应进入业务。"));
        if (await late.Completion.WaitAsync(TimeSpan.FromSeconds(10)) is not { State: ScheduledTaskState.Skipped, SkippedCount: 1 })
            throw new InvalidOperationException("过期申请未主动退出。");
        Console.WriteLine("PASS device queue and expiry");
        var busy = await center.ScheduleAsync<ReportJob>("Aot.Busy", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1) {
            MutexKey = "PLC.Line01"
        });
        if (await busy.Completion.WaitAsync(TimeSpan.FromSeconds(10)) is not
            { State: ScheduledTaskState.Failed, RunCount: 0, DispatchFailureCount: 1, LastError: InvalidOperationException })
            throw new InvalidOperationException("Quartz 设备等待上限没有生效。");
        Console.WriteLine("PASS Quartz mutex waiter limit");
        var timeout = await center.ScheduleAsync("Aot.Wait", new TaskSchedule.Once(DateTimeOffset.UtcNow) {
            MutexKey = "PLC.Line01", MutexTimeout = TimeSpan.FromMilliseconds(150)
        }, _ => throw new InvalidOperationException("等待超时不应执行业务。"));
        if (await timeout.Completion.WaitAsync(TimeSpan.FromSeconds(10)) is not
            { State: ScheduledTaskState.Failed, RunCount: 0, DispatchFailureCount: 1, LastError: TimeoutException })
            throw new InvalidOperationException("等待设备超时未正确记录。");
        blocked.Cancel();
        if ((await blocked.Completion.WaitAsync(TimeSpan.FromSeconds(10))).State != ScheduledTaskState.Cancelled)
            throw new InvalidOperationException("未能取消等待中的设备申请。");
    } finally {
        owner.Cancel();
        await owner.Completion.WaitAsync(TimeSpan.FromSeconds(10));
    }
    await Run("Aot.Reuse", new TaskSchedule.Background { MutexKey = "PLC.Line01" }, 1);
    Console.WriteLine("PASS device wait, timeout, cancellation and reuse");
    using var watchDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    await using (var changes = center.WatchAsync(watchDeadline.Token).GetAsyncEnumerator()) {
        var first = changes.MoveNextAsync();
        var pending = await center.ScheduleAsync("Aot.Pending", new TaskSchedule.Once(DateTimeOffset.UtcNow.AddHours(1)),
            _ => Task.CompletedTask);
        if (!await first || changes.Current.NextRunTime is null || !await pending.PauseAsync()
            || !await changes.MoveNextAsync() || changes.Current.State != ScheduledTaskState.Paused
            || !await pending.ResumeAsync() || pending.Snapshot.NextRunTime is null)
            throw new InvalidOperationException("计划暂停、恢复或状态通知异常。");
    }
    Console.WriteLine("PASS pause, resume and watch");
    if (await center.CancelModuleAsync("Aot").WaitAsync(TimeSpan.FromSeconds(10))
        is not [{ Id: "Aot.Pending", State: ScheduledTaskState.Cancelled, RunCount: 0 }])
        throw new InvalidOperationException("模块停止未正确移除待执行计划。");
    Console.WriteLine("PASS CancelModuleAsync");
    var notification = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    var group = new ScheduledNotificationGroup();
    var failed = await center.ScheduleAsync("Aot.Notify", new TaskSchedule.Once(DateTimeOffset.UtcNow,
        new OnceWorkOptions {
            NotificationGroup = group,
            OnFailure = _ => notification.TrySetResult(ScheduledNotificationGroup.CurrentGroup is not null
                && !group.Drained.IsCompleted)
        }), _ => throw new IOException());
    if (await failed.Completion.WaitAsync(TimeSpan.FromSeconds(10)) is not
        { LastFailedAt: not null, LastSucceededAt: null, AverageDuration: not null, MaxDuration: not null })
        throw new InvalidOperationException("单轮失败统计不完整。");
    await center.StopModuleAsync("Aot").WaitAsync(TimeSpan.FromSeconds(10));
    if (!notification.Task.IsCompletedSuccessfully || !await notification.Task)
        throw new InvalidOperationException("模块停止未等待定点通知或自定义分组没有跟踪通知。");
    await group.Drained.WaitAsync(TimeSpan.FromSeconds(10));
    Console.WriteLine("PASS metrics and notification drain");
    if (!center.StartModule("Aot")) throw new InvalidOperationException("模块登记入口未重新开放。");
    var bounded = await center.ScheduleAsync("Aot.Timeout", new TaskSchedule.Interval(TimeSpan.FromMilliseconds(150)) {
        RunTimeout = TimeSpan.FromMilliseconds(60), MaxConsecutiveFailures = 2
    }, token => Task.Delay(Timeout.InfiniteTimeSpan, token));
    if (await bounded.Completion.WaitAsync(TimeSpan.FromSeconds(10)) is not
        { State: ScheduledTaskState.Failed, RunCount: 2, ConsecutiveFailures: 2, LastError: TimeoutException, CleanupError: null })
        throw new InvalidOperationException("单轮超时或连续失败上限未生效。");
    Console.WriteLine("PASS module restart and timeout limits");
    var dailyFired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var daily = await center.ScheduleAsync("daily",
        new TaskSchedule.Daily(TimeOnly.FromDateTime(DateTime.UtcNow.AddMilliseconds(500)),
            new DailyWorkOptions { TimeZone = TimeZoneInfo.Utc }), _ => {
            dailyFired.TrySetResult();
            return Task.CompletedTask;
        });
    await dailyFired.Task.WaitAsync(TimeSpan.FromSeconds(10));
    daily.Cancel();
    if ((await daily.Completion.WaitAsync(TimeSpan.FromSeconds(10))).State != ScheduledTaskState.Cancelled)
        throw new InvalidOperationException("每日任务未正常停止。");
    Console.WriteLine("PASS daily");
    await Run("interval", new TaskSchedule.Interval(TimeSpan.FromMilliseconds(80), 2), 2);
    var report = await center.ScheduleAsync<ReportJob>("report", new TaskSchedule.Interval(TimeSpan.FromSeconds(1), 1));
    var reportResult = await report.Completion.WaitAsync(TimeSpan.FromSeconds(10));
    if (reportResult.State != ScheduledTaskState.Succeeded || reportResult.RunCount != 1)
        throw new InvalidOperationException("IJob 未成功执行。", reportResult.LastError);
    var fired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    var cron = await center.ScheduleAsync("cron", new TaskSchedule.Cron("0/1 * * * * ?"), _ => {
        fired.TrySetResult();
        return Task.CompletedTask;
    });
    await fired.Task.WaitAsync(TimeSpan.FromSeconds(10));
    cron.Cancel();
    if ((await cron.Completion.WaitAsync(TimeSpan.FromSeconds(10))).State != ScheduledTaskState.Cancelled)
        throw new InvalidOperationException("Cron 未正常停止。");
    Console.WriteLine("PASS cron");
} finally {
    await host.StopAsync(TimeSpan.FromSeconds(10));
}
Console.WriteLine("PASS Native AOT");

internal sealed class ReportJob : IJob {
    public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) {
        Console.WriteLine($"PASS IJob {context.JobDetail.Key.Name}");
        return ValueTask.CompletedTask;
    }
}
