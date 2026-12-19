using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Navigation;
using Scaffold.TaskManagementCenter;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("查询、取消与故障处理")]
[PageRouter<Control, DiDocsPage>(Target = "TaskCenterDocsManage", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(TaskCenterDocsManageViewModel))]
public partial class TaskCenterDocsManageViewModel : TaskCenterArticle {
    public override string Title => "查询、取消与故障处理";
    public override IReadOnlyList<DocsSection> Sections { get; }

    [ScaffoldConstructor(ServiceKeyed = nameof(TaskCenterDocsManageViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public TaskCenterDocsManageViewModel(ITaskManagementCenter center)
        : base("从一个工位的连接和断开开始，学会检查运行状态、处理重复点击、取消采集、等待退出和释放设备资源。") {
        Sections = [
            new("运行 Demo，取消一份还没到点的计划", "先说明示例变量：center 的类型是 ITaskManagementCenter，由本页 Docs ViewModel 的构造函数通过依赖注入获得。它是任务中心接口，具体实现由 AddTaskManagementCenter() 注册。stop 是页面提供的 CancellationToken。这里登记一小时后才会触发的任务，马上请求取消。观察顶部，正常应看到 Waiting、Cancelled、执行 0 次、已移出列表 True。没有等待一小时，因为取消令牌会通知定点队列移除待执行项。",
                """
                var handle = await center.ScheduleAsync(
                    "Docs.TaskCenter.Cancel",
                    new TaskSchedule.Once(DateTimeOffset.Now.AddHours(1)),
                    token => Task.Delay(100, token), stop);
                var before = handle.Snapshot.State;
                handle.Cancel(); // 只取消本页刚才登记的那一份。
                var final = await handle.Completion;
                var removed = center.Find(final.Id) is null;
                return $"取消前 {before}，结束后 {final.State}，执行 {final.RunCount} 次，已移出列表 {removed}。";
                """) { DemoCommand = Demo(async stop => {
                var handle = await center.ScheduleAsync(
                    "Docs.TaskCenter.Cancel",
                    new TaskSchedule.Once(DateTimeOffset.Now.AddHours(1)),
                    token => Task.Delay(100, token), stop);
                var before = handle.Snapshot.State;
                handle.Cancel(); // 只取消本页刚才登记的那一份。
                var final = await handle.Completion;
                var removed = center.Find(final.Id) is null;
                return $"取消前 {before}，结束后 {final.State}，执行 {final.RunCount} 次，已移出列表 {removed}。";
            }) },

            new("什么时候保存句柄，什么时候按 ID 查询", """
                发起任务的对象应保留 ScheduleAsync 返回的 ITaskHandle。它指向本次登记，即便中心之后用同一 ID 登记新计划，旧句柄也不会误停新计划。另一页面只知道 ID 时，使用 Find 查询当前活动任务。

                GetActive 返回本次读取的快照列表，后续状态变化不会自动刷新已绑定的列表。Find 返回 null 可能是从未登记、已经结束，或者查询 ID 拼错了。保留句柄可以查询最终结果。也可以在 appSettings.json 的 TaskManagement 节把 HistoryCapacity 设为 50，重启后用 GetHistory() 读取最近结束的 50 份计划。默认值 0 关闭历史记录。
                """,
                """
                // 放在刷新按钮的命令中。center 的类型为 ITaskManagementCenter，由构造函数注入。
                foreach (var row in center.GetActive()) {
                    var start = row.LastStartedAt?.ToLocalTime().ToString("HH:mm:ss") ?? "未运行";
                    System.Diagnostics.Debug.WriteLine(
                        $"{row.Id} {row.State} 开始 {start} " +
                        $"执行 {row.RunCount} 失败 {row.FailureCount}");
                }

                var current = center.Find("Line01.Read");
                if (current is not null) {
                    var snapshot = current.Snapshot;  // 一次读取，用同一份状态绘制整行
                    System.Diagnostics.Debug.WriteLine(snapshot.LastError?.Message);
                }
                """),

            new("中心容量、历史和配置项", """
                TaskManagement 节由根容器 IConfiguration 绑定，AddConfiguration 会读取桌面应用的 appSettings.json。整节可以省略，默认不限制中心活动计划总数、每模块数量和 Quartz 等设备的轮次数。中心配额与后台队列、定点队列、Quartz 自己的并发限制是分开的。

                MaxActiveTasks 和 MaxActiveTasksPerModule 必须为正数。登记占位、等待、运行、暂停、取消和 Quartz 收尾期间都占容量。模块名取任务 ID 第一个点号之前的部分，区分大小写。超过配额时 ScheduleAsync 抛 InvalidOperationException，失败登记会归还占位。WarningThreshold 只在活动数首次到达阈值时记录警告，回落后可以再次触发。

                HistoryCapacity 保存最终快照，默认 0 关闭；其中 LastError 仍是原异常对象。RunHistoryCapacity 保存最近实际进入业务的轮次，默认 0 关闭；逐轮记录只保存 ErrorType 等纯数据，不保留异常或业务委托。等待设备被拒、迟到跳过而没有进入业务的轮次不写入逐轮历史。

                MaxQuartzMutexWaiters 只限制本中心正在排队等设备的 Interval 和 Cron 轮次。DeviceFailureThreshold 与 DeviceCooldown 配置同一设备键的通信熔断。CancellationWarningAfter 只记录取消后迟迟未退出的警告，不强制杀掉驱动。DrainNotificationsOnModuleStop 默认开启，模块卸载会等待本模块排队和运行中的定点通知。

                修改配置文件后重启应用。也可以在 AddTaskManagementCenter 之后用 services.Configure<TaskManagementOptions> 覆盖指定属性；配置错误会在创建中心时阻止 Host 启动。
                """,
                """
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
                """, "JSON"),

            new("运行 Demo，查看当前任务总览", """
                点击按钮读取当前 Host 的活动计划，不会启动或取消任务。没有活动计划时各项都是零。要单独查看某个模块，可以调用 center.GetOverview("Line01")。

                等设备包含在等待数中，重试退避包含在执行数中。WithFailures 是最近连续失败次数仍大于零的活动计划数，后续成功一轮便会清零。
                """,
                """
                var current = center.GetOverview();
                return $"活动 {current.Active}，等待 {current.Waiting}（等设备 {current.WaitingForMutex}），" +
                       $"执行 {current.Running}（退避 {current.Retrying}），暂停 {current.Paused}，" +
                       $"取消中 {current.Cancelling}，收尾 {current.Finishing}，连续失败 {current.WithFailures}。";
                """) { DemoCommand = Demo(_ => {
                var current = center.GetOverview();
                return Task.FromResult($"活动 {current.Active}，等待 {current.Waiting}（等设备 {current.WaitingForMutex}），" +
                    $"执行 {current.Running}（退避 {current.Retrying}），暂停 {current.Paused}，" +
                    $"取消中 {current.Cancelling}，收尾 {current.Finishing}，连续失败 {current.WithFailures}。");
            }) },

            new("运行 Demo，查看设备队列和最近轮次", """
                GetDevices() 从内存中读取设备持有者、按申请顺序排列的等待者和熔断记录。持有者可能仍在等执行位置。设备空闲且无故障记录时不显示。

                在 appSettings.json 的 TaskManagement 节设置 RunHistoryCapacity 为 200，重启后可通过 GetRunHistory() 读取最近 200 个实际执行的轮次。默认 0 关闭。计划仍在运行时也能查，ID 复用后用 RegistrationId 区分。未进入业务就被拒绝或跳过的轮次不写入历史。
                """,
                """
                foreach (var device in center.GetDevices()) {
                    Console.WriteLine($"{device.MutexKey}，持有者 {device.OwnerId}，冷却至 {device.BlockedUntil}");
                    foreach (var waiter in device.Waiters)
                        Console.WriteLine($"{waiter.Id} 已等 {waiter.WaitDuration}");
                }
                foreach (var run in center.GetRunHistory().Take(5))
                    Console.WriteLine($"{run.Id} 第 {run.RunNumber} 轮，耗时 {run.Duration}，重试 {run.Retries} 次");
                """) { DemoCommand = Demo(_ => {
                var devices = center.GetDevices();
                var last = center.GetRunHistory().FirstOrDefault();
                var summary = $"设备 {devices.Count}，等待任务 {devices.Sum(d => d.Waiters.Count)}，冷却中 {devices.Count(d => d.BlockedUntil.HasValue)}。";
                return Task.FromResult(summary + (last is null ? "暂无逐轮记录。" :
                    $"最近一轮 {last.Id}，状态 {last.State}，耗时 {last.Duration.TotalMilliseconds:F1} 毫秒。"));
            }) },

            new("逐轮历史字段怎么读", """
                GetRunHistory() 返回最近结束的实际业务轮次，按结束时间从新到旧。用 RegistrationId 区分复用了相同 ID 的新旧计划，RunNumber 是本次登记内从 1 开始的轮次。状态只描述这一轮，取 Succeeded、Failed 或 Cancelled，不代表整条计划的最终状态。

                StartedAt 和 FinishedAt 是 UTC 时间。Duration 包含本轮通信重试和退避，但不含等设备、排队或等待触发的时间。MutexWait 是本轮等设备时长，StartDelay 是从计划触发时刻到进入业务的延迟。Retries 只数中心额外开始的调用，Quartz 原生立即重试不计入。ErrorType 只保存异常类型名，不保留异常对象或消息。

                只有进入过业务的轮次会写入记录。设备申请失败、迟到跳过、暂停撤销的触发和 Quartz 没有交给中心的中间漏触发不会生成逐轮记录，应查看对应计划的 FailureCount、DispatchFailureCount 或 SkippedCount。容量是全中心共享的，新的轮次结束后淘汰最早记录，Host 重启后清空。
                """,
                """
                foreach (var run in center.GetRunHistory().Take(10)) {
                    Console.WriteLine($"{run.Id} [{run.RegistrationId}] 第 {run.RunNumber} 轮 {run.State}");
                    Console.WriteLine($"开始 {run.StartedAt:u}，结束 {run.FinishedAt:u}，业务耗时 {run.Duration}");
                    Console.WriteLine($"等设备 {run.MutexWait}，计划延迟 {run.StartDelay}，重试 {run.Retries}，错误 {run.ErrorType}");
                }
                """),

            new("共用设备与通信重试", """
                两个模块访问同一台 PLC 时，任务 ID 分开命名，MutexKey 填相同的设备键。中心按申请顺序交接设备，等待时 IsWaitingForMutex 为 true。互斥覆盖业务及轮内重试，异步通知和直接访问驱动的代码需要另行协调。

                示例最多等设备一秒，省略 MutexTimeout 时默认不限时。等待超时或检测到循环等待时，DispatchFailureCount 和 FailureCount 各增加一次，RunCount 不变。进入业务后才计算 RunTimeout。内置后台和定点队列等待时可以处理其他工作，Quartz 仍占用原生执行位置。

                如果 Quartz 有 4 个执行位置，可在 appSettings.json 的 TaskManagement 节把 MaxQuartzMutexWaiters 设为 2，重启后最多允许 2 个 Quartz 轮次同时等设备。名额用完时，能立即取得设备的任务照常执行，需要排队的轮次记一次分发失败。填 0 表示设备忙时不排队，默认 null 表示不限。

                示例只用于可重复读取的操作。遇到输入输出、套接字或业务超时异常，最多再试两次，分别等 100 和 200 毫秒。重试和退避共用三秒期限。不要直接给启动设备、计数累加等操作开启重试，以免重复执行指令。
                """,
                """
                var rule = new TaskSchedule.Interval(TimeSpan.FromSeconds(5)) {
                    MutexKey = "PLC.Line01",
                    MutexTimeout = TimeSpan.FromSeconds(1),
                    RunTimeout = TimeSpan.FromSeconds(3),
                    Retry = new TaskRetryPolicy(2, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(500))
                };
                var handle = await center.ScheduleAsync("Line01.Read", rule, ReadAsync);
                """),

            new("设备连续故障或采样过期时怎么办", """
                在 TaskManagement 节把 DeviceFailureThreshold 设为 3，DeviceCooldown 设为 "00:00:30"，重启后同一个 MutexKey 连续三轮通信失败会冷却 30 秒。阈值默认 null，关闭熔断。重试耗尽只记一轮。冷却后下一轮成功就清零，通信失败会再次冷却。冷却期间拒绝的申请也会触发计划本身的失败停止策略。

                如果采样过期就没有意义，在 OnceWorkOptions 或 DailyWorkOptions 中同时设置 MaxLateness 和 ExpireWhileWaiting。下面的计划到期两秒后仍在等设备或执行位置就跳过。已经开始的业务继续按 RunTimeout 控制。MutexTimeout 先到时则按分发失败处理。
                """,
                """
                var options = new OnceWorkOptions(TimeSpan.FromSeconds(2)) { ExpireWhileWaiting = true };
                var rule = new TaskSchedule.Once(DateTimeOffset.UtcNow, options) { MutexKey = "PLC.Line01" };
                var handle = await center.ScheduleAsync("Line01.Sample", rule, ReadAsync);
                """),

            new("读懂一条计划的八种状态", """
                Waiting 表示等待触发，可能还没有开始，也可能上一轮已经结束，正在等下一轮。Running 表示工作已开始，RunCount 包括正在运行的这一轮。Cancelling 表示已请求停止，任务尚未完成收尾。

                Succeeded 表示计划正常结束。Failed 表示整条计划因错误结束。Cancelled 表示被取消。Skipped 表示单次定点计划迟到被跳过，或 Quartz 计划失去后续触发机会，例如末次执行被否决。每日计划的一轮迟到仍可继续等待明天。

                Paused 表示暂停后续触发，仍保留 ID 和容量。已经进入业务的 Quartz 作业退出本轮后才显示 Paused。调用 Cancel 可以直接取消暂停中的任务。

                RegisteredAt、LastStartedAt、LastFinishedAt 和 NextRunTime 采用 UTC，显示给现场人员前可调用 ToLocalTime。NextRunTime 表示计划触发时间，后台队列、暂停和结束时为空。LastFinishedAt 是最近一次业务结束时间，不能用它判断整个计划是否已结束。

                需要判断设备上一次正常通信的时间时，查看 LastSucceededAt。最近一次业务失败或超时记录在 LastFailedAt。LastStartDelay 从计划时刻算到进入业务，包含等设备的 LastMutexWait。AverageDuration 和 MaxDuration 只统计进入业务后的耗时。SkippedCount 只累加已确认的跳过，不能推算 Quartz 中间没有分发给中心的触发次数。
                """),

            new("暂停、恢复与状态订阅", """
                在暂停和恢复按钮里分别调用 await handle.PauseAsync() 和 await handle.ResumeAsync()。返回 true 表示执行器已接受变更。后台、单次和每日任务只能在出队前暂停。定点任务恢复后沿用迟到策略。Quartz 暂停时会撤销尚在等设备的这一轮，已经开始的业务继续执行。恢复后按后续排期和误触发策略运行。

                页面打开时使用 GetActive 读取当前计划。WatchAsync 从第一次开始枚举后接收变化，离开页面时取消令牌。每个订阅者保留最近 128 条待处理消息，界面繁忙时可重新查询 GetActive。用 RegistrationId 区分同名任务的不同登记。
                """,
                """
                await foreach (var item in center.WatchAsync(pageToken)) {
                    await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => {
                        var next = item.NextRunTime?.ToLocalTime().ToString("G") ?? "无";
                        System.Diagnostics.Debug.WriteLine($"{item.Id} {item.State} 下次执行 {next}");
                    });
                }
                """),

            new("完整示例，设备连接时启动，断开时停止", """
                新建 StationPolling.cs，把下方类放进去。构造参数 center 来自容器。示例故意用 Task.Delay 模拟读取，调试时在 ReadOnceAsync 中打断点。替换成设备 API 时保留 token，并等待本轮通信真正完成。

                StartAsync 和 StopAsync 用同一把异步锁串行处理。即使第一次启动仍在等待 Quartz 登记，第二次点击也会先等待。开始前检查本实例保存的句柄，避免重复开一条计划。停止时等当前通信退出，再清空句柄。
                """,
                """
                using Scaffold.TaskManagementCenter;

                public sealed class StationPolling(ITaskManagementCenter center) : IAsyncDisposable {
                    private readonly SemaphoreSlim _gate = new(1, 1);
                    private ITaskHandle? _handle;

                    public async Task StartAsync() {
                        await _gate.WaitAsync();
                        try {
                            if (_handle is { Completion.IsCompleted: false }) return;
                            _handle = await center.ScheduleAsync(
                                "Line01.Read",
                                new TaskSchedule.Interval(TimeSpan.FromSeconds(1)),
                                ReadOnceAsync);
                        } finally {
                            _gate.Release();
                        }
                    }

                    private static async Task ReadOnceAsync(CancellationToken token) {
                        token.ThrowIfCancellationRequested();
                        await Task.Delay(100, token); // 换成设备驱动的一次异步读取
                    }

                    public async Task StopAsync() {
                        await _gate.WaitAsync();
                        try {
                            if (_handle is null) return;
                            _handle.Cancel();
                            var final = await _handle.Completion;
                            System.Diagnostics.Debug.WriteLine(final.State);
                            _handle = null;
                        } finally {
                            _gate.Release();
                        }
                    }

                    // 释放前应先阻止按钮继续提交新的启停命令。
                    public async ValueTask DisposeAsync() {
                        await StopAsync();
                        _gate.Dispose();
                    }
                }
                """),

            new("如何让两个按钮操作同一个采集对象", """
                将 StationPolling 放到业务模块中。在模块的 RegisterTypes 里注册一次。让模块容器创建 ViewModel，并向它注入 StationPolling。下面两段分别放在模块类和 ViewModel 内。两个命令必须用同一个实例，否则停止按钮手里的 _handle 为空。

                用容器单例时，页面离开只按业务需要调用 StopAsync，实例交给模块容器异步释放。自行 new 时由创建者调用 DisposeAsync。别把长期采集对象写成启动按钮里的局部 await using 变量，方法返回时它会立即停止。
                """,
                """
                // 模块的 RegisterTypes 方法内，保留原有的注册。
                // 文件顶部需要 using Microsoft.Extensions.DependencyInjection;
                servicesCollection.AddSingleton<StationPolling>();

                // 以下成员放在已有的 partial ViewModel 内，例如 PollingViewModel。
                // 文件顶部需要 using CommunityToolkit.Mvvm.Input;
                private readonly StationPolling _polling;

                // 如果已经有构造函数，只合并参数和赋值。
                public PollingViewModel(StationPolling polling) {
                    _polling = polling;
                }

                [RelayCommand]
                private Task StartPollingAsync() => _polling.StartAsync();

                [RelayCommand]
                private Task StopPollingAsync() => _polling.StopAsync();
                """),

            new("把启动和停止命令绑定到页面", "点击启动后观察 ReadOnceAsync 的断点。再次点击启动不会创建第二条相同计划。点击停止后等 StopPollingAsync 返回，再断开设备连接。实际项目中也要给命令增加异常提示，例如显示重复 ID 或驱动错误。",
                """
                <StackPanel Orientation="Horizontal" Spacing="8">
                    <Button Content="启动采集" Command="{Binding StartPollingCommand}" />
                    <Button Content="停止采集" Command="{Binding StopPollingCommand}" />
                </StackPanel>
                """, "XML"),

            new("取消请求和真正退出之间有一段时间", """
                只想通知模块停机时可调用 center.Cancel("Line01.Read")。返回 true 表示本次发出了取消请求。找不到活动任务、已经取消或正在收尾时可能返回 false。需要安全断开设备时，应先找到句柄，再取消并等待 Completion。

                下面额外限制等待时间为五秒。WaitAsync 超时只结束调用方的等待，驱动可能仍在工作。此时保留句柄、报告超时并检查驱动，不能把设备标成已安全断开。五种计划在自己的回调内获取自身的 Completion 都会抛出 InvalidOperationException。提前缓存的 Task 无法拦截，也不要传回自己的回调里等待。

                回调里等待其他计划时请用 handle.WaitAsync(token)。如果定点任务 A 等后台任务 B，B 又等还在定点队列中的 C，中心会拒绝最后一次等待。Quartz 执行池也采用这条规则，即使暂时还有空闲位置也会提前拒绝。
                """,
                """
                public static async Task<bool> StopAndWaitAsync(ITaskHandle handle) {
                    handle.Cancel();
                    try {
                        await handle.Completion.WaitAsync(TimeSpan.FromSeconds(5));
                        return true; // 已经退出，可以继续检查最终状态
                    } catch (TimeoutException) {
                        return false; // 当前仍无法确认任务退出
                    }
                }
                """),

            new("模块卸载前停止整组计划", """
                在模块的退出流程中调用 StopModuleAsync。它会先关闭任务登记入口，再取消并等待现有计划。传入 Line01 会选中 Line01.Read 和 Line01.PLC.Write，保留 Line010.Read、line01.Read 和没有点号的 Line01。若只需取消现有计划，同时允许登记新任务，使用 CancelModuleAsync。

                默认还会等待已排队和正在执行的定点失败、跳过通知。即使活动任务数为零，通知仍可能在操作设备。只有通知不用再访问模块资源时才考虑关闭 TaskManagement 下的 DrainNotificationsOnModuleStop。CancelModuleAsync 不等待通知。

                多个模块可以共用业务通知分组。group.Drained 汇总所有已提交的通知，StopModuleAsync 仅等待本模块的通知。若通知正在等待任务 B，B 又试图停用该通知所属模块，中心会拒绝形成循环的等待。

                中途取消等待后，入口保持关闭。可以再次调用 StopModuleAsync 等待剩余任务和通知，在确认退出后释放设备。不要在正在停止的任务或对应通知内部调用。重新加载模块并准备好设备后，调用 center.StartModule("Line01") 开放登记，旧计划不会自动重建。
                """,
                """
                var results = await center.StopModuleAsync("Line01");
                foreach (var item in results) {
                    System.Diagnostics.Debug.WriteLine($"{item.Id} {item.State}");
                    if (item.LastError is { } error) System.Diagnostics.Debug.WriteLine(error);
                    if (item.CleanupError is { } cleanup) System.Diagnostics.Debug.WriteLine(cleanup);
                }
                """),

            new("失败和跳过通知怎样运行", """
                Once 和 Daily 的 OnFailure、OnSkipped 回调由定点执行器的独立通知队列运行，不占用业务调度名额。因此通知可能晚于业务结果和句柄 Completion。通知回调的错误不会改写任务快照中的业务结果。

                AddScheduledTimeWork 的 notificationConcurrency 控制同时执行的通知数。缓冲区有界时容量为 256。BoundedWait 会等待队列腾出空间，BoundedDropWrite 会丢弃新到的通知，Unbounded 不设队列上限。桌面启动配置使用 BoundedDropWrite，所以这些回调适合刷新界面或发非关键提醒，不应作为唯一的工单、审计或告警持久化途径。

                退出模块前，StopModuleAsync 默认会等本模块已提交的通知真正退出。把同一个 ScheduledNotificationGroup 传给多条 Daily 或 Once 规则，可以按业务组追踪和排空通知。通知可能访问设备或模块服务，释放这些资源前应确认回调已完成。
                """,
                """
                var notifications = new ScheduledNotificationGroup();
                var options = new DailyWorkOptions {
                    NotificationGroup = notifications,
                    OnFailureAsync = (failure, token) => {
                        logger.LogWarning(failure.Error, "定时采集失败");
                        return ValueTask.CompletedTask;
                    }
                };
                """),

            new("限制单轮通信时间和连续失败次数", """
                五种计划均可设置 RunTimeout，期限从每轮执行开始计算。到期后驱动响应令牌并抛出取消异常时，本轮记录 TimeoutException。驱动若忽略令牌，中心仍需等待它真正退出，不能提前释放设备。

                Daily、Interval 和 Cron 可以设置 MaxConsecutiveFailures。下面的示例每五秒执行一次，连续三次失败后停止，一轮成功就重新计数。要检查手动取消后迟迟未退出的计划，可在 appSettings.json 的 TaskManagement 节设置 CancellationWarningAfter 为 "00:00:10"，重启后等待十秒仍未退出会告警一次。
                """,
                """
                var rule = new TaskSchedule.Interval(TimeSpan.FromSeconds(5)) {
                    RunTimeout = TimeSpan.FromSeconds(2),
                    MaxConsecutiveFailures = 3
                };
                var handle = await center.ScheduleAsync("Line01.Read", rule,
                    token => Task.Delay(100, token)); // 换成支持取消的设备读取方法
                """),

            new("失败发生在哪个阶段", """
                登记阶段可能出现同名 ID、队列已满、时间规则无效或宿主正在关闭。用 try/catch 包住 await ScheduleAsync。登记之前令牌已取消也可能直接抛出 OperationCanceledException。

                执行阶段发生的业务异常要通过最终快照读取。下面故意让第一次采集失败，第二次成功。保持 StopOnFailure 为 false 时，预期最终状态 Succeeded，RunCount 为 2，FailureCount 为 1，LastError 仍能看到第一次的错误。设成 true 后再试，预期只执行一次，状态 Failed。
                """,
                """
                var round = 0;
                var handle = await center.ScheduleAsync(
                    "Practice.Failure",
                    new TaskSchedule.Interval(TimeSpan.FromSeconds(1), Count: 2,
                        StopOnFailure: false),
                    token => {
                        token.ThrowIfCancellationRequested();
                        if (++round == 1) throw new IOException("模拟第一次通信超时");
                        return Task.CompletedTask;
                    });
                var final = await handle.Completion;
                System.Diagnostics.Debug.WriteLine(
                    $"{final.State} {final.RunCount} {final.FailureCount} {final.LastError?.Message}");
                """),

            new("怎样把采集结果安全地显示到 Avalonia 页面", "后台委托没有 UI 线程保证。读取和计算放在后台，界面赋值交给 Dispatcher.UIThread。下例放进第一篇已有 Message 属性的 ViewModel，使用页面自己的生命周期令牌。若采集属于全局服务，不要长期捕获已离开的页面。可以通过 MessagePipe 发布数据，由页面自行订阅和退订。",
                """
                // 在 ViewModel 的异步方法中，stop 在页面离开时取消。
                var handle = await _center.ScheduleAsync(
                    "Station01.PagePreview",
                    new TaskSchedule.Interval(TimeSpan.FromSeconds(2)),
                    async token => {
                        await Task.Delay(100, token);
                        var text = $"最近读取 {DateTime.Now:HH:mm:ss}";
                        await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => {
                            if (!token.IsCancellationRequested) Message = text;
                        });
                    }, stop);
                // 保存 handle 供离开页面时取消，UI 线程不要使用 .Wait() 或 .Result。
                """),

            new("释放责任和容易漏掉的地方", """
                中心由根容器管理，业务方不用释放。句柄没有 Dispose，长期计划应在业务结束时 Cancel，然后等待 Completion。传入的 CancellationTokenSource 由创建者在不再使用后释放，Dispose 本身不会发出取消。

                离开页面、关闭模块和退出整个应用是三件事。只属于页面的预览随页面停止。要跨页面运行的设备采集由模块服务持有，模块停用前先停止任务。整个 Host 关闭时中心会通知所有剩余计划退出。若回调捕获了数据库作用域或已关闭的设备，即使其他模块仍能查到计划，下一轮也会失败。
                """)
        ];
    }
}
