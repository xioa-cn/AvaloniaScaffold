using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Navigation;
using Scaffold.TaskManagementCenter;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("第一次运行后台任务")]
[PageRouter<Control, DiDocsPage>(Target = "TaskCenterDocsStart", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(TaskCenterDocsStartViewModel))]
public partial class TaskCenterDocsStartViewModel : TaskCenterArticle {
    public override string Title => "第一次运行后台任务";
    public override IReadOnlyList<DocsSection> Sections { get; }

    [ScaffoldConstructor(ServiceKeyed = nameof(TaskCenterDocsStartViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public TaskCenterDocsStartViewModel(ITaskManagementCenter center)
        : base("第一次接触任务调度时，先试着让设备在后台读取一次数据。跑通后再把同一段代码改成每秒采集一次。") {
        Sections = [
            new("先点一次“运行 Demo”", "按钮会向当前应用的后台队列提交一次模拟读取。观察页面顶部，空闲时约 300 毫秒后会显示“任务 Succeeded，执行 1 次，失败 0 次”。再点一次可以重新运行。下面是按钮里的工作代码，center 由模块容器提供，stop 是离开页面时会取消的令牌。",
                """
                var handle = await center.ScheduleAsync(
                    "Docs.TaskCenter.Read",
                    new TaskSchedule.Background(),
                    async token => {
                        // 模拟一次设备通信，不会访问真实 PLC。
                        await Task.Delay(300, token);
                    },
                    stop);

                var result = await handle.Completion;
                return $"任务 {result.State}，执行 {result.RunCount} 次，失败 {result.FailureCount} 次。";
                """) { DemoCommand = Demo(async stop => {
                var handle = await center.ScheduleAsync(
                    "Docs.TaskCenter.Read",
                    new TaskSchedule.Background(),
                    async token => {
                        // 模拟一次设备通信，不会访问真实 PLC。
                        await Task.Delay(300, token);
                    },
                    stop);

                var result = await handle.Completion;
                return $"任务 {result.State}，执行 {result.RunCount} 次，失败 {result.FailureCount} 次。";
            }) },

            new("先认识四个名字，尤其是 center", """
                center 是一个变量名，静态类型是 Scaffold.TaskManagementCenter.ITaskManagementCenter。它是任务中心的公开接口，负责登记、查找、查询和停止计划。它不是 TaskSchedule、任务句柄，也不是 IServiceProvider。

                AddTaskManagementCenter() 把该接口注册到依赖注入容器。容器实际提供内部实现 TaskManagementCenter，每个 Host 只有一个共享实例；模块和 ViewModel 应通过构造函数注入接口，不要自己 new 实现类。下面的完整例子里，构造函数参数名叫 center，因此方法中可以直接写 center.ScheduleAsync。示例代码中的 center 都遵循这个约定。

                在本页 Demo 中，center 是 Docs 页 ViewModel 构造函数收到的 ITaskManagementCenter 参数。stop 是 Demo 页面提供的 CancellationToken，用来在页面离开时取消该计划。

                "Docs.TaskCenter.Read" 是任务 ID。推荐用模块名、设备号和动作命名，例如 Packaging.PLC01.Read。只要上一份计划还在活动列表里，同一个 ID 就不能再登记。

                TaskSchedule 决定什么时候执行。Background 表示排进后台队列，轮到自己时执行一次。

                handle 是这次登记返回的句柄。它能告诉你现在执行到哪里、总共运行了几次，也能单独取消这份计划。
                """,
                """
                using Scaffold.TaskManagementCenter;

                public sealed class StationService(ITaskManagementCenter center) {
                    public Task<ITaskHandle> StartAsync(CancellationToken stop) =>
                        center.ScheduleAsync("Station01.Read",
                            new TaskSchedule.Background(), ReadOnceAsync, stop);

                    private static Task ReadOnceAsync(CancellationToken token) =>
                        Task.Delay(300, token);
                }
                """),

            new("第一步，确认项目能找到接口", """
                已经引用 Scaffold.ConnectionLayer 的模块可以直接在 .cs 文件顶部写 using Scaffold.TaskManagementCenter。如果编辑器仍然找不到接口，打开当前业务模块的 .csproj，检查项目引用。

                以下路径适用于 Project 下的一级模块，例如 Project/Station01/Station01.csproj。把 ItemGroup 放在 Project 元素里面。其他目录请用 IDE 的“添加项目引用”选择 Scaffold.TaskManagementCenter，避免手算相对路径。
                """,
                """
                <ItemGroup>
                    <ProjectReference Include="..\..\Common\Scaffold.TaskManagementCenter\Scaffold.TaskManagementCenter.csproj" />
                </ItemGroup>
                """, "XML"),

            new("第二步，看懂启动项目已经做了什么", """
                现有桌面项目已完成注册，业务模块可以直接看第三步。下面摘自 ScaffoldStartup/Program.cs。前面三个调用提供执行器。AddConfiguration 加载 appSettings.json，AddTaskManagementCenter 读取可选的 TaskManagement 节，统一管理计划。已有后台队列和 Quartz 工厂时，中心会复用它们。定点注册发现已有 IScheduledTimeWork 时会保留先前选定的并发数和通知策略。

                两个 4 分别控制定点业务并发和通知并发。BoundedDropWrite 表示通知积压时允许丢弃新通知，不会丢弃要执行的业务计划。
                """,
                """
                .AddBackgroundWork()
                .AddScaffoldQuartz()
                .AddScheduledTimeWork(maxConcurrency: 4, notificationConcurrency: 4,
                    bufferMode: NotificationBufferMode.BoundedDropWrite)
                .AddConfiguration()
                .AddTaskManagementCenter()
                // 保留原有的配置、模块注册等调用。
                .AddSharedService()
                .BuildHostAndOpenChild();
                """),

            new("容量、历史和日志配置在哪里生效", """
                AddTaskManagementCenter 会读取根容器 IConfiguration 的 TaskManagement 节。桌面启动链里的 AddConfiguration 会加载 appSettings.json。整个配置节可省略，默认不额外限制中心活动计划数，也不保留已结束计划或逐轮历史。配置修改后重启 Host 生效。

                想在代码中覆盖配置文件中的个别值，在 AddTaskManagementCenter 之后调用 services.Configure<TaskManagementOptions>，只赋值需要覆盖的属性。容量限制统计的是中心登记的计划，执行器自己的并发和队列限制仍然生效。

                默认使用 Host 的日志工厂。只有要给任务中心和 Quartz 巡检指定单独的 ILoggerFactory 时，才传入 AddTaskManagementCenter(loggerFactory)。传入的工厂仍由创建方负责释放。
                """,
                """
                services.AddTaskManagementCenter();
                services.Configure<TaskManagementOptions>(options => {
                    options.MaxActiveTasks = 1000;
                    options.MaxActiveTasksPerModule = 100;
                    options.HistoryCapacity = 50;
                    options.RunHistoryCapacity = 200;
                });
                services.AddSharedService();
                """),

            new("自己写一个 Host 时怎样验证", """
                已有桌面项目不用复制这一段。若想脱离页面练习，创建一个 .NET 10 控制台项目，添加上一节的引用，把下面整段复制到 Program.cs。运行后控制台应打印 Succeeded 1。这里只使用默认配置，所以 AddTaskManagementCenter 会自动补齐三个执行器。

                Build 创建容器，StartAsync 启动消费者。漏掉 StartAsync 时，排队任务可能一直等不到执行。最后用 StopAsync 通知各执行器停止，再释放 Host。
                """,
                """
                using Microsoft.Extensions.DependencyInjection;
                using Microsoft.Extensions.Hosting;
                using Scaffold.TaskManagementCenter;

                var builder = Host.CreateApplicationBuilder();
                builder.Services.AddTaskManagementCenter();
                using var host = builder.Build();
                await host.StartAsync();
                try {
                    var center = host.Services.GetRequiredService<ITaskManagementCenter>();
                    var handle = await center.ScheduleAsync("Demo.Read",
                        new TaskSchedule.Background(),
                        token => Task.Delay(300, token));

                    var result = await handle.Completion;
                    Console.WriteLine($"{result.State} {result.RunCount}");
                } finally {
                    await host.StopAsync();
                }
                """),

            new("第三步，在已有页面中注入任务中心", """
                打开由模块容器创建的 ViewModel。把 ITaskManagementCenter center 加到已有构造函数的参数列表，把它保存到只读字段。已有的 [Service]、[PageRouter]、[ScaffoldConstructor] 以及其他构造函数参数都要保留。下面用一个独立的服务类展示完整写法，也可以把它的字段和方法合并进已有 ViewModel。

                把 ReadOnceAsync 传给中心时不要加括号。这里交出去的是一个以后可以执行的方法。调度器轮到这一项时，才会创建本轮的 token 并调用它。
                """,
                """
                using Scaffold.TaskManagementCenter;

                public sealed class StationReader {
                    private readonly ITaskManagementCenter _center;

                    public StationReader(ITaskManagementCenter center) {
                        _center = center;
                    }

                    // 每次调用只读一轮。先用延时模拟设备响应。
                    private static async Task ReadOnceAsync(CancellationToken token) {
                        token.ThrowIfCancellationRequested();
                        await Task.Delay(300, token);
                    }

                    public Task<ITaskHandle> StartAsync(TaskSchedule rule,
                        CancellationToken stop = default) {
                        return _center.ScheduleAsync(
                            "Station01.PLC.Read", rule, ReadOnceAsync, stop);
                    }
                }
                """),

            new("第四步，给页面加一个读取按钮", """
                如果上一步保留了独立的 StationReader 类，把它和 ViewModel 放在同一命名空间。下面的成员放进继承 ViewModelBase 的 partial ViewModel 类中。示例用 StationViewModel 作为类名。已有构造函数时只合并参数和赋值，保留项目原有的注册特性。为文件添加 using CommunityToolkit.Mvvm.Input; 和 using Scaffold.TaskManagementCenter;。

                RelayCommand 根据 ReadAsync 生成 ReadCommand。按钮异步等待期间，界面可以继续响应。完成后读取最终快照，再更新绑定属性。真实设备通信要把 token 继续传给驱动或网络方法。
                """,
                """
                private readonly ITaskManagementCenter _center;

                public StationViewModel(ITaskManagementCenter center) {
                    _center = center;
                }

                private string _message = "等待读取";
                public string Message {
                    get => _message;
                    private set => SetProperty(ref _message, value);
                }

                [RelayCommand]
                private async Task ReadAsync(CancellationToken stop) {
                    try {
                        var reader = new StationReader(_center);
                        var handle = await reader.StartAsync(new TaskSchedule.Background(), stop);
                        Message = "已登记，等待读取结果";
                        var result = await handle.Completion;
                        Message = result.LastError?.Message
                            ?? $"状态 {result.State}，已执行 {result.RunCount} 次";
                    } catch (OperationCanceledException) {
                        Message = "登记已取消";
                    } catch (Exception error) {
                        Message = $"登记失败。{error.Message}";
                    }
                }
                """),

            new("第五步，绑定命令并核对结果", "把下面的控件放到对应 .axaml 页面的布局里。页面的 DataContext 必须是上一步的 ViewModel，使用编译绑定时还要核对 x:DataType。点击后先看到等待提示，随后显示执行次数。若按钮完全没有响应，先在 ReadAsync 第一行打断点，再检查命令名称和数据上下文。",
                """
                <StackPanel Spacing="8">
                    <Button Content="读取一次" Command="{Binding ReadCommand}" />
                    <TextBlock Text="{Binding Message}" />
                </StackPanel>
                """, "XML"),

            new("两个 await 各等到什么时候", """
                第一个 await 等到中心接受计划。此时可能还在排队，执行很快的工作也可能已经结束。第二个 await 等整条计划结束，得到 TaskSnapshot。执行失败时检查 State 和 LastError。

                试着把按钮里的 new TaskSchedule.Background() 换成 new TaskSchedule.Interval(TimeSpan.FromSeconds(1), Count: 3)。首次尽快执行，再触发两次，最后显示执行 3 次。省略 Count 后会一直重复，初始化代码不应在这里等 Completion。下一页会详细解释怎么选规则。
                """)
        ];
    }
}
