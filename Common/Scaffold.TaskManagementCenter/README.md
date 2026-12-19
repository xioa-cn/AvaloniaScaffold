# 任务调度中心

根容器和模块子容器注入同一个 `ITaskManagementCenter`。每个任务有一个区分大小写的 ID、一条时间规则和一个工作委托。只管理通过中心登记的计划，直接使用原队列或 Quartz 的旧代码可以继续运行。

## 源码目录与阅读顺序

```text
Scaffold.TaskManagementCenter
├── ITaskManagementCenter.cs
├── TaskManagementCenter.cs
├── TaskManagementOptions.cs
├── TaskManagementExtensions.cs
├── Core
│   ├── ManagedTask.cs
│   ├── ManagedTask.Control.cs
│   ├── TaskWaitGraph.cs
│   ├── TaskChanges.cs
│   └── TaskRegistry.cs
├── Executors
│   ├── BackgroundTaskExecutor.cs
│   ├── ScheduledTaskExecutor.cs
│   └── QuartzTaskExecutor.cs
├── Monitoring
│   ├── TaskMonitorService.cs
│   ├── TaskHistory.cs
│   └── TaskMetrics.cs
└── Logging
    └── TaskLog.cs
```

1. 先看 [接口和调度规则](ITaskManagementCenter.cs)，再从 [中心入口](TaskManagementCenter.cs) 的 `ScheduleAsync` 跟进一次登记。根目录的 `TaskManagementExtensions` 和 `TaskManagementOptions` 分别负责容器注册和可选配置。
2. [TaskRegistry.Reserve](Core/TaskRegistry.cs) 在同一把锁内检查模块入口、ID 和容量。提交失败也会调用 `Release` 归还名额。模块批量停止时，登记表先通过 [TaskWaitGraph](Core/TaskWaitGraph.cs) 检查整批等待关系，再发出取消请求。
3. 按规则进入 [后台执行器](Executors/BackgroundTaskExecutor.cs)、[定点执行器](Executors/ScheduledTaskExecutor.cs) 或 [Quartz 执行器](Executors/QuartzTaskExecutor.cs)。前两者把队列返回的原始任务绑定到句柄，Quartz 还要确认登记、接入 [统一巡检](Monitoring/TaskMonitorService.cs) 并在结束时清理作业。
4. 每轮业务从 [ManagedTask.ExecuteRoundAsync](Core/ManagedTask.cs) 进入，[TaskMetrics](Monitoring/TaskMetrics.cs) 计算成功、失败、跳过和耗时指标。[句柄控制](Core/ManagedTask.Control.cs) 处理等待、暂停和恢复，[TaskChanges](Core/TaskChanges.cs) 向订阅者推送快照。
5. 整条计划退出时，`FinishAsync` 清除业务引用，登记表释放 ID 并将已接受的计划交给 [TaskHistory](Monitoring/TaskHistory.cs) 按容量归档，随后完成 `Completion`。查日志时从 [TaskLog](Logging/TaskLog.cs) 对照事件和字段。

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

如果 Host 已经调用 `AddQuartz()`，中心会补上 Quartz 托管服务。已经调用过 `AddQuartzHostedService()` 或 `AddScaffoldQuartz()` 时仍只启动一个托管服务，并沿用已有的启停配置。

## 可选的日志工厂

默认调用 `services.AddTaskManagementCenter()` 即可。任务中心沿用 Host 的日志配置，不要求使用者创建日志工厂。桌面入口已通过 `AddLogger(loggerFactory)` 配好日志，因此保留无参调用。

如果希望任务中心和巡检服务使用单独的输出目标或过滤规则，首次注册时传入已有的 `ILoggerFactory`。

```csharp
services.AddTaskManagementCenter(loggerFactory)
        .AddSharedService();
```

两种写法任选一种。后续重复注册不会更换工厂。外部工厂由调用方在 Host 释放后自行释放，Quartz、队列和其他模块仍使用 Host 原有的日志配置。

任务中心按 `TaskId` 记录登记、单轮失败和最终状态，结束记录包含执行次数和失败次数。重复计划每轮成功时不额外写日志。可分别按分类 `Scaffold.TaskManagementCenter.TaskManagementCenter` 和 `Scaffold.TaskManagementCenter.TaskMonitorService` 配置过滤规则。

## 可选的容量限制和历史记录

桌面端的 `AddConfiguration()` 加载运行目录下的 `appSettings.json`。`AddTaskManagementCenter()` 和带日志工厂的重载都会读取根容器 `IConfiguration` 中的 `TaskManagement` 节。修改后重启应用生效。其他 Host 可以自行选择配置源，也可以省略整个配置节。

默认值见 `ScaffoldStartup/appSettings.json`。可空选项均为 `null`，历史容量为 `0`，只沿用各执行器已有的限制。要启用限额、告警和历史记录，可以把该节改成下面的示例，保留同级的 `Startup` 和 `Authorization`。

```json
{
  "TaskManagement": {
    "MaxActiveTasks": 1000,
    "MaxActiveTasksPerModule": 100,
    "MaxQuartzMutexWaiters": 2,
    "WarningThreshold": 800,
    "HistoryCapacity": 50,
    "RunHistoryCapacity": 200,
    "DeviceFailureThreshold": 3,
    "DeviceCooldown": "00:00:30",
    "CancellationWarningAfter": "00:00:10",
    "DrainNotificationsOnModuleStop": true
  }
}
```

| 配置项 | 含义 | 取值 |
|---|---|---|
| `MaxActiveTasks` | 同一个 Host 内的活动计划总数上限 | 正整数，`null` 不限制 |
| `MaxActiveTasksPerModule` | 每个模块的活动计划数上限 | 正整数，`null` 不限制 |
| `MaxQuartzMutexWaiters` | 本中心所有 Interval 和 Cron 同时等待设备的轮次数上限 | 非负整数，`0` 表示设备忙时立即报告分发失败，`null` 不限制 |
| `WarningThreshold` | 全局活动计划数达到该值时记录警告 | 正整数，不能超过已设置的全局上限，`null` 关闭 |
| `HistoryCapacity` | 内存保留的已结束计划数量 | 非负整数，`0` 关闭 |
| `RunHistoryCapacity` | 所有计划合计保留的业务轮次数 | 非负整数，默认 `0` 关闭 |
| `DeviceFailureThreshold` | 相同设备键的连续通信失败轮数达到此值后熔断 | 正整数，默认 `null` 关闭 |
| `DeviceCooldown` | 熔断后再次允许访问设备前的等待时间 | 默认 `"00:00:30"`，范围为 1 至 4294967294 毫秒 |
| `CancellationWarningAfter` | 请求取消后仍未结束的计划达到期限时记录一次警告，继续等待退出 | 时间段，例如 `"00:00:10"` 表示十秒，`null` 关闭 |
| `DrainNotificationsOnModuleStop` | 停用模块和重新开放前等待内置定点通知退出 | 默认 `true`，设为 `false` 时模块自行管理通知使用的资源 |

也可以只用代码配置。配置按注册顺序应用，想覆盖文件中的某一项时，在 `AddTaskManagementCenter()` 之后调用 `Configure`，只给需要覆盖的属性赋值。创建中心时会校验最终值，配置错误会阻止 Host 启动。

```csharp
services.AddTaskManagementCenter();
services.Configure<TaskManagementOptions>(options => {
    options.MaxActiveTasks = 1000;
    options.MaxActiveTasksPerModule = 100;
    options.MaxQuartzMutexWaiters = 2;
    options.WarningThreshold = 800;
    options.HistoryCapacity = 50;
    options.RunHistoryCapacity = 200;
    options.DeviceFailureThreshold = 3;
    options.DeviceCooldown = TimeSpan.FromSeconds(30);
    options.CancellationWarningAfter = TimeSpan.FromSeconds(10);
});
services.AddSharedService();
```

登记中、等待、运行和取消中的计划均占用容量。超过上限的登记会抛出 `InvalidOperationException`，登记失败会归还占位。活动数到达告警阈值时写入警告，回落后可以再次触发。

模块名称取 ID 首个点号前的部分，区分大小写。例如 `Station01.Read` 与 `Station01.Write` 共用配额。无前缀的 ID 归入同一组，快照中的 `ModuleName` 为 null，需要按句柄或完整 ID 停止。

`center.GetHistory()` 按结束顺序从新到旧返回最近的最终快照。超过容量时淘汰最早的一条，进程退出后清空。快照中的 `LastDuration` 是最近结束的一轮耗时，`ConsecutiveFailures` 是连续失败轮数。计划收尾时会清除最终快照中的定点回调，但历史仍会持有异常对象。

想查一条仍在运行的采集计划最近几轮的结果，开启 `RunHistoryCapacity` 后使用 `GetRunHistory()`。每轮退出后写一条，按最近结束的轮次优先返回。计划取消前已进入业务的轮次也会保留。未执行业务就跳过或被拒绝的轮次只更新计划统计。历史不保存业务委托或异常对象，重启后清空。

```csharp
var registration = handle.Snapshot.RegistrationId;
foreach (var run in center.GetRunHistory().Where(r => r.RegistrationId == registration).Take(5)) {
    Console.WriteLine($"第 {run.RunNumber} 轮 {run.State}，重试 {run.Retries} 次，耗时 {run.Duration}，错误 {run.ErrorType}");
}
```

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

## 多个模块访问同一台设备

例如生产模块定时采集 PLC，质检模块偶尔读取同一条连接。给两条计划不同的 ID，设置相同的 `MutexKey`。其他设备使用不同的键，仍可并行工作。

```csharp
const string device = "PLC.Line01";
var poll = await center.ScheduleAsync("Production.Read",
    new TaskSchedule.Interval(TimeSpan.FromSeconds(5)) {
        MutexKey = device,
        MutexTimeout = TimeSpan.FromSeconds(1),
        RunTimeout = TimeSpan.FromSeconds(3),
        Retry = new TaskRetryPolicy(MaxRetries: 2,
            Delay: TimeSpan.FromMilliseconds(100),
            MaxDelay: TimeSpan.FromMilliseconds(500))
    }, ReadProductionAsync);

var check = await center.ScheduleAsync("Quality.Check",
    new TaskSchedule.Once(DateTimeOffset.UtcNow) { MutexKey = device },
    ReadQualityAsync);
```

- 互斥键在一个 Host 内区分大小写。只有通过同一中心登记、设置相同键的业务才会互斥。直接调用驱动、其他进程以及通知回调仍需自行协调。
- 同一键按实际申请顺序交接设备。等待时 `State` 为 `Waiting`，`IsWaitingForMutex` 为 true。取消或超时只移除本次申请，其他申请的顺序不变。取得设备后仍可能等待执行名额，进入业务时才开始计算单轮耗时和 `RunTimeout`。
- 内置后台和定点队列在等待设备时继续取下一项，实际业务仍受原并发上限约束。Once 和 Daily 在出队时检查迟到，取得设备和执行名额后再按原到期时间复核 `MaxLateness`，过期则跳过并按原规则通知。Quartz 为保留原生执行上下文，等设备时仍占用执行位置。自定义队列直接调用委托同样有互斥保护，但不会自动让出执行位置。
- `MutexTimeout` 可选，必须与 `MutexKey` 一起设置。默认不限时，上例的生产采集最多等一秒。等待超时或申请设备时发现循环等待，`DispatchFailureCount`、`FailureCount` 和 `ConsecutiveFailures` 各增加一次，可触发连续失败停止策略。此时不增加 `RunCount`，不更新 `LastFailedAt`，也不启动通信重试。申请已经超时的轮次即使超过迟到容限也只报失败。
- 取得设备后，业务及本轮重试全部结束才释放。驱动应当响应取消并设置通信超时。不要在持有设备时等待依赖同一设备的其他任务，跨任务等待请用 `handle.WaitAsync(token)`。

### 过期后主动退出设备等待

例如采样点超过两秒就失去价值，可在内置定点队列的 `OnceWorkOptions` 或 `DailyWorkOptions` 开启 `ExpireWhileWaiting`。从计划到期时刻计算容限，出队后等待设备或执行位置期间超限就退出，单次任务结束为 `Skipped`，每日任务安排下一天，按原有策略发送跳过通知。进入业务后不再受此期限影响。

```csharp
var options = new OnceWorkOptions(TimeSpan.FromSeconds(2)) { ExpireWhileWaiting = true };
var sample = await center.ScheduleAsync("Quality.Sample",
    new TaskSchedule.Once(DateTimeOffset.UtcNow, options) { MutexKey = "PLC.Line01" },
    ReadQualityAsync);
```

默认关闭主动过期，仍在出队时和进入业务前复核迟到。开启时必须设置 0 至 4294967293 毫秒的 `MaxLateness`。若 `MutexTimeout` 先到，按设备申请失败报告。主动过期先到则只计跳过。计划取消优先于迟到跳过。尚未出队或已暂停的工作仍在取出时检查迟到。

### 查看设备占用和熔断状态

```csharp
foreach (var device in center.GetDevices()) {
    Console.WriteLine($"{device.MutexKey} 由 {device.OwnerId} 持有 {device.HeldDuration}，冷却至 {device.BlockedUntil}");
    foreach (var waiter in device.Waiters)
        Console.WriteLine($"  {waiter.Id} 已等待 {waiter.WaitDuration}");
}
```

`GetDevices()` 返回持有者、按申请顺序排列的等待者和开启熔断后留有故障记录的设备。持有者可能还在等执行位置。设备空闲且无故障记录后，查询中就不再出现它。

启用 `DeviceFailureThreshold` 后，同一中心内的所有模块按 `MutexKey` 共享故障计数。仅在一轮最后仍因 `IOException`、`SocketException` 或 `TimeoutException` 失败时计一次，包括响应运行超时的轮次。重试后成功会清零。设备申请失败、容器自身故障和协作取消不累加设备故障。

达到阈值时，已排队的任务会在交接时复核，新申请会立即检查。冷却中的申请记一次分发失败，不调用驱动。到期后由下一轮独占设备尝试通信，成功清零，通信再次失败就重新冷却。空闲且冷却结束的故障记录在一天无新故障后按需清除。若还设置了计划级 `MaxConsecutiveFailures`，冷却期间的拒绝也可能使计划停止，停止的计划需要重新登记。

### 避免设备等待占满 Quartz

例如 Quartz 最多同时执行 4 个作业，将 `TaskManagement.MaxQuartzMutexWaiters` 设为 2，所有模块合计最多有 2 个 Quartz 轮次排队等设备。第 3 个轮次如果能立即取得设备，仍可正常执行。如果也需要排队，会立即收到 `InvalidOperationException`。设为 0 时，每个轮次只尝试立即取得设备。后台、单次和每日任务仍可排队。

等待数达到上限时，中心会把这次拒绝记为一次分发失败，按 `StopOnFailure` 和 `MaxConsecutiveFailures` 决定是否继续。Quartz 监听器可以观察到异常，类型化作业不会创建业务作用域。已经排队的申请取得设备、取消或超时后会归还等待名额。

建议将上限设得比 Quartz 的并发数小，并按设备设置 `MutexTimeout` 控制每次等待的时长。上限只约束本中心排队等设备的轮次，正在通信的业务和其他模块直接提交给 Quartz 的作业仍会占用执行位置。默认 `null` 保留原有等待行为。

### 通信失败后有限重试

默认关闭。只对重复调用不会产生额外副作用的业务启用。读设备通常可以重试，启动电机、产品计数加一等写操作需要先确认设备具备去重能力。

上例每轮最多调用三次。遇到 `IOException`、`SocketException` 或业务抛出的 `TimeoutException` 时，先等 100 毫秒再试，仍失败就等 200 毫秒。指定 `MaxDelay` 时等待间隔逐次翻倍并受其限制，省略时使用固定间隔。所有尝试和等待共享三秒单轮期限。计划取消、单轮超时和 Quartz 原生作业指令不会启动中心重试。

每次实际开始额外尝试时，`RetryCount` 加一。退避期间可查看 `NextRetryAt`。本轮最终成功时只计一次执行，中间错误写入警告日志。全部尝试失败时只记一次失败，并交给原有通知和停止策略。类型化作业每次尝试都会创建新作用域。

类型化作业的作用域创建、作业解析或作用域释放失败时，`ScopeError` 保留该异常。中心不会因为释放资源发生通信异常而重做已执行的操作。如果业务和释放同时失败，`LastError` 保留业务异常。Quartz 原生重试指令仍按下文的原生作业规则处理。

### 查看运行总览

```csharp
var all = center.GetOverview();
var station = center.GetOverview("Production");
Console.WriteLine($"活动 {all.Active}，执行 {all.Running}，等待 {all.Waiting}");
Console.WriteLine($"生产模块等设备 {station.WaitingForMutex}，退避 {station.Retrying}");
```

总览只统计仍占用 ID 的计划。活动数包含等待、执行、暂停、取消中和正在归档的计划。等设备属于等待，退避属于执行，这两项无需重复相加。`WithFailures` 只统计连续失败尚未清零的活动计划。查询已经结束的任务请使用原句柄或 `GetHistory()`。

## 单轮超时与连续失败停止

以下计划每五秒触发一次，每轮给设备通信两秒时间。连续三轮失败时结束，成功一轮后重新计数。

```csharp
var rule = new TaskSchedule.Interval(TimeSpan.FromSeconds(5)) {
    RunTimeout = TimeSpan.FromSeconds(2),
    MaxConsecutiveFailures = 3
};
var handle = await center.ScheduleAsync("Station01.Read", rule, ReadAsync);
```

- 五种规则都可以设置 `RunTimeout`。它只计算本轮业务时间，范围为 1 至 4294967294 毫秒。Once 和 Daily 仍可用 `Options.RunTimeout`，同时指定时优先使用规则上的值。
- 五种规则的单轮期限都由句柄控制。到期后业务抛出取消异常时记为超时失败，业务自行处理后正常返回时更新 `LastSucceededAt`。整条计划取消不会更新成功时间。驱动不响应时仍需等待它退出，执行位置和任务 ID 不会被提前释放。设备驱动本身也应设置通信超时。
- `MaxConsecutiveFailures` 仅适用于 Daily、Cron、Interval，默认不限制。跳过一轮不改变计数。Daily 也可在 `DailyWorkOptions` 设置，同样以规则上的值优先。启用 `StopOnFailure` 可在首次普通失败时停止。
- Quartz 显式立即重试也计入连续失败。达到上限时，中心向 Quartz 发送停止当前触发器的异常，原始异常保留在 `InnerException` 和句柄的 `LastError` 中。

## 如何判断一次操作是失败、取消还是跳过

| 发生的事情 | 句柄中看到的结果 |
| --- | --- |
| 调用方取消计划，业务响应传入的令牌并退出 | 最终为 `Cancelled`，这次退出不增加失败次数 |
| 取消过程中关闭设备抛出普通异常 | 最终为 `Failed`，可以从 `LastError` 取得故障原因 |
| 业务内部的请求单独超时并抛出取消异常，本轮令牌仍有效 | 本轮计一次失败，原始异常保存在 `LastError.InnerException`。若计划因此结束，最终为 `Failed` |
| 任务响应 `RunTimeout` 并抛出取消异常 | 记录 `TimeoutException`，重复计划根据停止策略决定是否继续 |
| Cron 错过触发时间，Quartz 判定为误触发并按 `DoNothing` 跳过 | 还有后续时间点就继续等待。若已错过最后一次，最终为 `Skipped`，保留之前各轮的统计并释放 ID |

例如某个计划执行三次，第二次网络请求单独超时，第三次成功。使用默认的失败后继续策略时，最终结果是 `Succeeded`、`RunCount = 3`、`FailureCount = 1`，仍可以查看第二次的异常。

## Quartz 统一巡检

每个 Host 启动一个 `TaskMonitorService`，每秒取出到期的 Cron 和 Interval 计划，正常并发为 4。业务正常结束、失败停止和取消直接通知中心，无需等待巡检。

1. 长期运行的计划每 30 秒检查一次触发器状态，接近末次触发时按剩余时间缩短间隔。暂停、等待和执行中的计划继续保留。
2. 当触发器消失、耗尽或出错时，再按原触发器的完整键查询已预留及执行中的实例，避免把尚未进入业务方法的请求误判为跳过。
3. 确认没有执行实例后，末次跳过或被否决的计划以 `Skipped` 结束，触发器错误或调度器已关闭时以 `Failed` 结束。
4. 每次巡检最多等待 5 秒。超时会请求取消并忽略迟到的结果，等原查询真正退出后再安排重试。其他计划可以继续使用备用名额。包括超时未退出的查询在内，最多同时保留 8 个实际查询。全部名额被占用时会等空位，数据库驱动仍应配置命令超时。

立即触发的作业也要等待 Quartz 确认登记成功后才调用业务。如果存储已写入但登记随后失败，中心会核对 Host 和本次登记标识，尝试清理匹配的作业，并向调用方抛出原登记异常。

中心串行尝试清理至多三次，只移除按本次 `RegistrationId` 命名的触发器。句柄最多等三秒，超时后会释放活动 ID 并以 `Failed` 结束，`CleanupError` 记录超时，`LastError` 保留原业务错误。忽略取消的存储操作仍可能继续，返回后再按原流程补偿，不改写已发布的快照。

同一 Host 复用旧 ID 时，会先核对归属并暂停旧触发器，确认旧分发退出后再移除它。存储不可用或旧分发未退出时，新登记仍可能失败。其他模块不要复用中心的触发器键或给中心作业挂接额外触发器。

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
- 传给 `ScheduleAsync` 的令牌控制整条计划。停止是协作式的，业务代码要响应令牌。五种计划在自己的回调中获取自身的 `Completion` 都会抛出 `InvalidOperationException`。
- Quartz 已决定计划结果并开始清理时，`Cancel()` 返回 `false`。等待 `Completion` 后再复用 ID，清理超时时同时检查 `CleanupError`。
- 每日、Cron 和未指定总次数的间隔计划通常持续运行。不要在模块初始化中等待它们结束。模块卸载前应取消并等待自己登记的计划，再释放被委托使用的资源。
- 任务结束自动移出活动列表。要查看最终结果请保留句柄。Host 停止时中心会先取消剩余计划，模块无需释放中心或关闭 Quartz。
- 后台队列串行消费。父任务可以通过中心登记另一个后台任务，但在回调内获取同一队列未完成句柄的 `Completion` 会抛出 `InvalidOperationException`。退出父任务后再等待，或者直接调用子业务方法。不要提前缓存完成任务后再传回串行回调等待，这种等待无法从句柄拦截。定点回调内不能再次向同一个定点执行器登记任务。
- 定点单次计划默认过期仍执行。可传入 `new OnceWorkOptions(TimeSpan.FromMinutes(1))`，迟到超过一分钟时状态为 `Skipped`。每日计划默认使用本地时区，可通过 `DailyWorkOptions.TimeZone` 指定时区。计划钟点落入夏令时跳时区间时，默认顺延到跳时区间后的首个有效时刻；可设 `InvalidTime = InvalidTimePolicy.Skip` 跳过该 occurrence，该跳过会增加 `SkippedCount` 并触发 `OnSkipped` 通知。回拨日的重复钟点由 `AmbiguousTime` 选择较早、较晚或跳过。

## 设备通信与运行指标

`LastMutexWait` 记录最近实际开始的一轮申请设备花了多久。`LastStartDelay` 从计划时刻算到进入业务，包含排队和设备等待。后台工作没有计划时刻，此值为 null。业务耗时 `LastDuration` 只从进入业务开始计算。逐轮历史的对应字段为 `MutexWait`、`StartDelay` 和 `Duration`。

判断设备最近一次成功通信的时间可读 `LastSucceededAt`，失败不会覆盖上次成功时间。`LastFailedAt` 记录最近一次业务失败或超时。两者都是 UTC，未发生过时为空。登记失败、调度器出错或清理异常不会改写业务通信时间。

`AverageDuration` 和 `MaxDuration` 统计当前登记内已经结束的所有业务轮次，包括执行中取消的轮次。排队和跳过不计入耗时。`SkippedCount` 统计定点迟到跳过与中心确认的 Quartz 末次跳过。共享 Quartz 在中间轮次静默跳过或否决触发时，中心没有逐轮通知，不推算次数。

## 跨执行器等待

等待图也会检查设备队列里排在目标前面的申请。例如后台 A 等待定点 C，而 C 还需要先让后台 B 取得并释放设备。B 需要 A 的执行位置，中心会拒绝形成该循环的等待，避免交接后锁死。

在业务回调内等待另一个计划时，使用句柄的 `WaitAsync` 并传入等待期限。每一层都使用该入口时，中心能检查显式等待链和后台队列的串行依赖。例如后台任务 A 等待定点任务 B，B 再等待排在 A 后面的后台任务 C，形成循环的那次等待会抛出 `InvalidOperationException`。

```csharp
using var wait = CancellationTokenSource.CreateLinkedTokenSource(token);
wait.CancelAfter(TimeSpan.FromSeconds(10));
var result = await child.WaitAsync(wait.Token);
```

取消等待只会解除这次依赖，不会停止子任务。`CancelModuleAsync` 和 `StopModuleAsync` 在关闭入口或取消任何任务前，先把整批依赖登记到同一等待图，发现循环就拒绝整批操作。直接等待 `child.Completion`、提前缓存的 Task、其他 Host 和业务锁无法纳入完整的等待链检查。

同一后台队列内不能获取未完成任务的 `Completion`。Once 和 Daily 共用定点执行器，Interval 和 Cron 共用 Quartz 执行池。同池回调不能获取仍在等待或已暂停计划的 `Completion`，也不能经 `WaitAsync` 直接或间接等待它们。例如定点任务 A 等后台任务 B，B 再等排队的定点任务 C，形成该链的最后一次等待会被拒绝。即使当时还有空闲位置也会拒绝，避免并发增加时所有执行位置互相等待。需要汇总一批任务时，请在执行器回调外等待。

## 暂停和恢复

在暂停按钮调用 `await handle.PauseAsync()`，在恢复按钮调用 `await handle.ResumeAsync()`。返回值表示执行器是否接受了本次变更。已暂停的计划仍占用 ID 和容量，支持直接取消。已经进入业务的工作不会被强制中断。

| 计划 | 暂停与恢复行为 |
|---|---|
| Background | 只暂停尚在队列中的工作，其他工作可继续执行。恢复时排到原优先级的尾部 |
| Once、Daily | 只暂停尚未出队的工作。恢复时沿用原到期时间，按 MaxLateness 决定执行或跳过 |
| Interval、Cron | 暂停时撤销正在等设备的本轮申请并计一次跳过。已进入业务的轮次仍显示 Running，退出后显示 Paused。恢复后按后续排期和原生误触发策略执行 |

共享 Quartz 的其他模块可能修改触发器。中心在设备等待结束时复核实际暂停状态，外部暂停生效后会跳过该轮。恢复应答晚于触发时，按调度器的实际状态决定是否执行。没有新分发或控制操作时由统一巡检最终校准。已经进入业务的轮次不会因暂停被强制中断。

## 下次执行时间和状态通知

`NextRunTime` 是执行器最近报告的 UTC 计划时刻，实际开始时间还受负载影响。每日任务每次重排后按实际时区和夏令时规则更新。后台任务没有固定时刻，暂停、取消、结束和暂时没有下次排期时也返回 null。

```csharp
await foreach (var item in center.WatchAsync(pageToken)) {
    var next = item.NextRunTime?.ToLocalTime().ToString("G") ?? "无";
    Console.WriteLine($"{item.Id} {item.RegistrationId} {item.State} 下次执行 {next}");
}
```

每位订阅者从开始枚举时独立接收变化。每个缓冲最多保留最新 128 条，旧变化可能被覆盖。页面打开后用 `GetActive()` 初始化和校准列表，使用 `RegistrationId` 区分同名新旧计划，更新 Avalonia 控件时切回 UI 线程。页面离开时取消令牌或退出枚举。需要可靠取得某一任务的最终结果时等待原句柄。

## 模块卸载时批量停止

整个 Host 退出时，内置定点服务会请求通知取消，并在 Host 停机期限内等待回调真正退出。无模块前缀的计划也适用。到期仍有通知没有退出时会记录警告，驱动应响应取消并自行设置通信超时。

只想取消当前一批计划时使用 `CancelModuleAsync`，仍允许登记新计划。卸载模块时，从退出流程显式调用 `StopModuleAsync`，中心会在同一把锁内关闭登记入口并选取要取消的句柄。例如下方代码会选中 `Station01.Read` 和 `Station01.Sensor.Write`，不会选中 `Station010.Read`、`station01.Read` 或没有点号的 `Station01`。无需启用模块容量或历史记录。

```csharp
var results = await center.StopModuleAsync("Station01", stoppingToken);
foreach (var result in results.Where(item => item.State == ScheduledTaskState.Failed)) {
    Console.WriteLine($"{result.Id} 业务或调度异常 {result.LastError}");
    Console.WriteLine($"{result.Id} 清理异常 {result.CleanupError}");
}
```

中心一次选定当前句柄，向整批发出取消请求，再等待所有结果。已在取消或收尾的计划也会被等待。之后新登记的计划不受影响，即使复用了原 ID。不要在该模块自己的任务里等待整批退出，中心会在发出任何请求前拦截自等待。

若传入的令牌在调用前已取消，中心不会发出请求。等待期间取消令牌只会中断调用方的等待，业务仍可能使用设备。此时 `StopModuleAsync` 关闭的入口保持关闭，可再次调用等待收尾。确认任务退出后再释放资源。

默认开启通知排空。`StopModuleAsync` 还会等待本模块已经排队或正在执行的定点失败和跳过通知，包括原句柄早已结束的回调。通知超过分发期限仍未响应取消时，中心会继续等待实际回调退出。空结果表示没有活动计划，仍可能需要等待通知。等待期间可以通过调用方令牌退出并稍后重试。请从模块退出流程发起停用，避免在通知内等待通知队列本身。

通知回调中的 `WaitAsync` 也参与等待检查。如果模块 A 的通知等待任务 B，而 B 又调用 `StopModuleAsync("A")`，后发起的等待会抛出 `InvalidOperationException`。若被拒绝的是停止请求，模块入口仍保持开放。

可以将同一个 `ScheduledNotificationGroup` 传给多条 Once 或 Daily 规则。其 `Drained` 汇总所有已提交的通知，每个模块停止时只等待本模块的通知。先阻止新通知产生，再读取 `Drained`，避免把当前批次已排空误当成今后不会再有通知。

`CancelModuleAsync` 和单个句柄的 `Completion` 不等待通知。若设置 `DrainNotificationsOnModuleStop = false`，或自行替换定点执行器且未接入通知跟踪，释放资源前需要另行确认通知已退出。

模块重新加载并准备好设备后，调用 `center.StartModule("Station01")` 重新开放登记，再按需提交新计划。旧计划或需排空的通知尚未退出时会拒绝开放。中心不自动释放模块容器，也不会自动重建旧计划。

## 复用已有 Quartz 作业

在根容器注册 `services.AddScoped<ReportJob>()`，然后通过同一个中心登记。

```csharp
var report = await center.ScheduleAsync<ReportJob>(
    "Reports.Daily", new TaskSchedule.Cron("0 0 8 ? * MON-FRI", TimeZoneInfo.Local));
```

每次触发都会创建独立作用域并调用 `ReportJob.Execute`，结束后异步释放作用域。作业从第二个参数接收取消令牌。Quartz 调度的是中心的分发作业，`context.JobDetail.Key.Name` 对应任务 ID，组名为 `Scaffold.TaskManagementCenter`。同一计划禁止并发重入。原作业类上的调度属性和已有触发器不会自动迁移。

执行异常会交回 Quartz。计划未取消且未达到连续失败上限时，原生 `JobExecutionException` 中的 `RefireImmediately` 优先于停止指令和 `StopOnFailure`。立即重试仍属于同一次触发，每次进入业务方法都会增加 `RunCount`。没有立即重试时，`UnscheduleFiringTrigger` 和 `UnscheduleAllTriggers` 都会使这条单触发器计划失败并结束。收到取消请求后不再进入新的业务轮次。

中心保存的是当前进程内的委托和状态，应用重启后需重新登记。不要直接通过共享调度器删除中心管理的作业，使用句柄或中心的取消方法。
