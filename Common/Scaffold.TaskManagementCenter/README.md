# 任务调度中心

根容器和模块子容器注入同一个 `ITaskManagementCenter`。每个任务有一个区分大小写的 ID、一条时间规则和一个工作委托。只管理通过中心登记的计划，直接使用原队列或 Quartz 的旧代码可以继续运行。

## 注册

桌面入口已经调用 `AddTaskManagementCenter()`。在其他 Host 中使用时先注册中心，再调用 `AddSharedService()`。如果已有后台队列、定点调度或 Quartz 配置，请把它们放在中心之前，中心只补充缺少的执行器。

```csharp
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Shared;
using Scaffold.TaskManagementCenter;

services.AddTaskManagementCenter()
        .AddSharedService();
```

Host 启动后执行器才会消费任务。模块只注入接口，不需要自建调度器。引用了 `Scaffold.ConnectionLayer` 的项目可以直接使用该接口，其他模块可引用 `Scaffold.TaskManagementCenter.csproj`。

## 换时间规则，业务代码保持不变

下面的方法可以放进业务服务。把 `CollectAsync` 里的模拟等待替换为实际采集代码，继续传递 `token`。

```csharp
using Scaffold.TaskManagementCenter;

public sealed class StationService(ITaskManagementCenter center) {
    private static Task CollectAsync(CancellationToken token) =>
        Task.Delay(TimeSpan.FromMilliseconds(100), token);

    public Task<ITaskHandle> StartAsync(TaskSchedule schedule, CancellationToken token = default) =>
        center.ScheduleAsync("Station01.Collect", schedule, CollectAsync, token);
}
```

下面任选一条规则作为 `schedule`。同一个 ID 同时只能有一份活动计划。

| 时间需求 | 传入的规则 | 执行器 |
| --- | --- | --- |
| 尽快执行一次 | `new TaskSchedule.Background()` | 后台优先级队列 |
| 十分钟后执行一次 | `new TaskSchedule.Once(DateTimeOffset.Now.AddMinutes(10))` | 定点调度 |
| 每天早上八点 | `new TaskSchedule.Daily(new TimeOnly(8, 0))` | 定点调度 |
| 立即开始，每五秒一次，总共三次 | `new TaskSchedule.Interval(TimeSpan.FromSeconds(5), Count: 3)` | Quartz |
| 每周一到周五早上八点 | `new TaskSchedule.Cron("0 0 8 ? * MON-FRI")` | Quartz |

```csharp
var handle = await station.StartAsync(new TaskSchedule.Interval(TimeSpan.FromSeconds(5), Count: 3));
var result = await handle.Completion;
Console.WriteLine($"{result.Id} 执行了 {result.RunCount} 次，失败 {result.FailureCount} 次");
if (result.LastError is { } error) Console.WriteLine(error.Message);
```

`ScheduleAsync` 等待登记完成。ID 重复、队列已满和规则无效会在登记时抛出异常。执行阶段的异常通过最终快照的 `LastError` 返回。重复计划默认可以在一轮失败后继续，最终状态为 `Succeeded` 时也要查看 `FailureCount`。希望首次失败就结束时，给 Interval 或 Cron 传入 `StopOnFailure: true`，每日计划使用 `DailyWorkOptions.StopOnFailure`。

## 查询与停止

```csharp
foreach (var item in center.GetActive())
    Console.WriteLine($"{item.Id} {item.State} {item.LastStartedAt}");

var task = center.Find("Station01.Collect");
if (task is not null) {
    task.Cancel();
    var final = await task.Completion;
    Console.WriteLine(final.State);
}
```

- 只需要发出停止请求时，可调用 `center.Cancel(id)`。持有句柄时优先调用 `handle.Cancel()`，旧句柄不会取消复用相同 ID 的新计划。
- 传给 `ScheduleAsync` 的令牌控制整条计划。停止是协作式的，业务代码要响应令牌。任务内部不要等待自己的 `Completion`。
- 每日、Cron 和未指定总次数的间隔计划通常持续运行。不要在模块初始化中等待它们结束。模块卸载前应取消并等待自己登记的计划，再释放被委托使用的资源。
- 任务结束自动移出活动列表。要查看最终结果请保留句柄。Host 停止时中心会先取消剩余计划，模块无需释放中心或关闭 Quartz。
- 后台队列串行消费，适合有限时长的工作。常驻轮询可用 Interval，每轮执行一次采集。定点回调内不能再次向同一个定点执行器登记任务。
- 定点单次计划默认过期仍执行。可传入 `new OnceWorkOptions(TimeSpan.FromMinutes(1))`，迟到超过一分钟时状态为 `Skipped`。每日计划默认使用本地时区，可通过 `DailyWorkOptions.TimeZone` 指定时区。

## 复用已有 Quartz 作业

在根容器注册 `services.AddScoped<ReportJob>()`，然后通过同一个中心登记。

```csharp
var report = await center.ScheduleAsync<ReportJob>(
    "Reports.Daily", new TaskSchedule.Cron("0 0 8 ? * MON-FRI", TimeZoneInfo.Local));
```

每次触发都会创建独立作用域并调用 `ReportJob.Execute`，结束后异步释放作用域。作业从第二个参数接收取消令牌。Quartz 调度的是中心的分发作业，`context.JobDetail.Key.Name` 对应任务 ID，组名为 `Scaffold.TaskManagementCenter`。同一计划禁止并发重入。原作业类上的调度属性和已有触发器不会自动迁移。

中心保存的是当前进程内的委托和状态，应用重启后需重新登记。不要直接通过共享调度器删除中心管理的作业，使用句柄或中心的取消方法。
