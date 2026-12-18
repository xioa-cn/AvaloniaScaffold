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
            new("运行 Demo，取消一份还没到点的计划", "这里登记一小时后才会触发的任务，马上请求取消。观察顶部，正常应看到 Waiting、Cancelled、执行 0 次、已移出列表 True。没有等待一小时，因为取消令牌会通知定点队列移除待执行项。",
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

                GetActive 返回本次读取的快照列表，后续状态变化不会自动刷新已绑定的列表。Find 返回 null 可能是从未登记、已经结束，或者查询 ID 拼错了。想知道上一轮为什么结束，必须保留旧句柄或把最终结果记入日志。
                """,
                """
                // 放在刷新按钮的命令中。center 由构造函数注入。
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

            new("读懂一条计划的七种状态", """
                Waiting 表示等待触发，可能还没有开始，也可能上一轮已经结束，正在等下一轮。Running 表示工作已开始，RunCount 包括正在运行的这一轮。Cancelling 表示已请求停止，任务尚未完成收尾。

                Succeeded 表示计划正常结束。Failed 表示整条计划因错误结束。Cancelled 表示被取消。Skipped 表示单次定点计划因为迟到而没有执行。每日计划的一轮迟到仍可继续等待明天。

                RegisteredAt、LastStartedAt、LastFinishedAt 采用 UTC，显示给现场人员前可调用 ToLocalTime。计划尚未执行时后两项可以为空。LastFinishedAt 是最近一次业务结束时间，不能用它判断整个计划是否已结束。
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

                下面额外限制等待时间为五秒。WaitAsync 超时只结束调用方的等待，驱动可能仍在工作。此时保留句柄、报告超时并检查驱动，不能把设备标成已安全断开。不要在任务自身的委托中等待自己的 Completion，那会让本轮工作永远等自己返回。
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
