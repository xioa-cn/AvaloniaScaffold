using System.Runtime.CompilerServices;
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
