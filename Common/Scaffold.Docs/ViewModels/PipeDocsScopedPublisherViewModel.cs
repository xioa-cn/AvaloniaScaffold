using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("作用域消息与窗口隔离")]
[PageRouter<Control, DiDocsPage>(Target = "PipeDocsScopedPublisher", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(PipeDocsScopedPublisherViewModel))]
public partial class PipeDocsScopedPublisherViewModel : ViewModelBase, IDocsArticle, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(PipeDocsScopedPublisherViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public PipeDocsScopedPublisherViewModel() { }

    public string PageTitle => "MessagePipe 文档";
    public string Title => "作用域消息与窗口隔离";
    public string Breadcrumb => $"开发文档  /  MessagePipe  /  {Title}";
    public string Summary => "两个窗口同时编辑、两批工件同时加工时，为每个独立操作创建一个作用域。用四组结果验证隔离是否生效。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("使用前先看：谁负责释放？", "创建作用域的一方负责 Dispose 或 DisposeAsync。作用域创建的发布端、订阅端及消息核心随该作用域释放。若订阅者提前退出，必须提前 Dispose 自己的订阅句柄。建议即使同寿命也让 using 管理句柄，先解除监听，最后再释放作用域。不要释放从外面传进来的 IServiceProvider。"),
        new("什么算同一个作用域？", "一个模块容器可以创建多个作用域。约定每次编辑、每批工件或每次导入拥有自己的 scope。打开时调用 CreateScope，所有参与者从该 scope.ServiceProvider 获取服务，结束时释放。即使属于同一个模块，来自不同作用域的 Scoped 接口也不会互相传递消息。"),
        new("IScopedPublisher<T> 隔离两个窗口", "下面的类放在业务模块中，文件顶部引入 MessagePipe 和 Microsoft.Extensions.DependencyInjection。在 OnInitialized 中调用 ScopedPublishExample.Run(containerProvider)。first 和 second 来自同一模块，订阅者只接收 first 的发布。把第二次发布也改为从 first 解析，草稿就会被改写。",
            """
            /// <summary>隔离两个编辑窗口的草稿。</summary>
            public static class ScopedPublishExample {
                /// <summary>预期返回“窗口 A 的草稿”。</summary>
                public static string Run(IServiceProvider module) {
                    using var first = module.CreateScope();
                    using var second = module.CreateScope();

                    // 每个窗口创建独立作用域，必须从对应作用域的 ServiceProvider 解析 Scoped 接口。
                    var draft = "";
                    var subscriber = first.ServiceProvider.GetRequiredService<IScopedSubscriber<string>>();
                    using var subscription = subscriber.Subscribe(text => draft = text);
                    first.ServiceProvider.GetRequiredService<IScopedPublisher<string>>().Publish("窗口 A 的草稿");
                    second.ServiceProvider.GetRequiredService<IScopedPublisher<string>>().Publish("窗口 B 的草稿");
                    return draft;
                }
            }
            """),
        new("IScopedAsyncPublisher<T> 报告导入进度", "在异步命令中调用 await ScopedAsyncPublishExample.RunAsync(module)，module 为注入的 IServiceProvider。先创建 job，再建立订阅。Progress 用引用类型包装数字。离开方法时先取消订阅，再释放作用域。",
            """
            /// <summary>在单次导入任务内异步报告进度。</summary>
            public static class ScopedAsyncPublishExample {
                public sealed record Progress(int Percent);

                /// <summary>预期返回“10% → 100%”。</summary>
                public static async Task<string> RunAsync(IServiceProvider module, CancellationToken cancellationToken = default) {
                    using var job = module.CreateScope();
                    var publisher = job.ServiceProvider.GetRequiredService<IScopedAsyncPublisher<Progress>>();
                    var subscriber = job.ServiceProvider.GetRequiredService<IScopedAsyncSubscriber<Progress>>();
                    var steps = new List<string>();
                    using var subscription = subscriber.Subscribe((step, token) => {
                        token.ThrowIfCancellationRequested();
                        steps.Add($"{step.Percent}%");
                        return ValueTask.CompletedTask;
                    });

                    // 在任务作用域释放前等待所有回调完成。下次导入创建新作用域，进度互不影响。
                    await publisher.PublishAsync(new(10), cancellationToken);
                    await publisher.PublishAsync(new(100), cancellationToken);
                    return string.Join(" → ", steps);
                }
            }
            """),
        new("IScopedPublisher<TKey, T> 在批次内按工位分流", "先按作用域排除批次 B，再按键排除出口，剩下的就是 A01。作用域由容器管理，键由业务代码提供。把两个批次放进同一作用域，就失去了第一层隔离。",
            """
            /// <summary>按批次和工位隔离条码。</summary>
            public static class ScopedKeyedPublishExample {
                /// <summary>预期返回“条码 A01”。</summary>
                public static string Run(IServiceProvider module) {
                    using var batchA = module.CreateScope();
                    using var batchB = module.CreateScope();
                    var publisher = batchA.ServiceProvider.GetRequiredService<IScopedPublisher<string, string>>();
                    var subscriber = batchA.ServiceProvider.GetRequiredService<IScopedSubscriber<string, string>>();
                    var barcode = "";
                    using var subscription = subscriber.Subscribe("入口", value => barcode = value);

                    // 作用域和键都匹配才能送达。下面只有第一条消息符合条件。
                    publisher.Publish("入口", "A01");
                    publisher.Publish("出口", "A02");
                    batchB.ServiceProvider.GetRequiredService<IScopedPublisher<string, string>>().Publish("入口", "B01");
                    return $"条码 {barcode}";
                }
            }
            """),
        new("IScopedAsyncPublisher<TKey, T> 记录指定轴的校准结果", "一次校准只创建一个作用域。X、Y 两个轴分别上报，监听者只订阅 X。第二次校准创建新的作用域，避免收到另一轮的数据。",
            """
            /// <summary>在一次校准中按轴编号异步记录结果。</summary>
            public static class ScopedKeyedAsyncPublishExample {
                /// <summary>预期返回“X 轴校准完成”。</summary>
                public static async Task<string> RunAsync(IServiceProvider module, CancellationToken cancellationToken = default) {
                    using var calibration = module.CreateScope();
                    var services = calibration.ServiceProvider;
                    var publisher = services.GetRequiredService<IScopedAsyncPublisher<string, string>>();
                    var subscriber = services.GetRequiredService<IScopedAsyncSubscriber<string, string>>();
                    using var report = new StringWriter();

                    // 同一次校准中的各轴共享作用域，用键筛选要写入报告的轴。
                    using var subscription = subscriber.Subscribe("X", async (status, token) => {
                        await report.WriteAsync($"X 轴{status}".AsMemory(), token);
                    });
                    await publisher.PublishAsync("Y", "正在校准", cancellationToken);
                    await publisher.PublishAsync("X", "校准完成", cancellationToken);
                    return report.ToString();
                }
            }
            """),
        new("单例服务怎样发起一次独立任务？", "不要把 Scoped 发布者长期保存在单例字段里。给管理器注入 IServiceScopeFactory，按任务创建作用域，在作用域内解析收发双方。任务中含有需要异步释放的服务时，使用 await using 和 CreateAsyncScope。",
            """
            await using var job = scopeFactory.CreateAsyncScope();
            var services = job.ServiceProvider;
            var receiver = services.GetRequiredService<IScopedSubscriber<string>>();
            var sender = services.GetRequiredService<IScopedPublisher<string>>();
            using var listener = receiver.Subscribe(Console.WriteLine);
            sender.Publish("这条消息只属于当前任务");
            """),
        new("发送原理：怎样选择这一批的订阅列表？", "调用 CreateScope 会得到独立的服务解析范围。同一作用域内第一次解析 IScopedPublisher<T> 或 IScopedSubscriber<T> 时，容器按需创建 ScopedMessageBrokerCore<T>。另一端在同一作用域解析时得到同一个核心。第二个 scope 会创建另一份核心。带键消息先按这个作用域选择核心，再按键匹配。"),
        new("把收发拆成两个类，怎样保证它们使用同一个作用域？", "定义一个发送进度的 ImportJob 和一个收集进度的 ImportPanel。将两者都注册成 Scoped。让同一次导入的负责人先创建一个作用域，再从它的 ServiceProvider 解析这两个类。创建顺序也很重要，先拿到面板让它建立订阅，再启动作业。",
            """
            public sealed record ImportedRows(int Count);

            public sealed class ImportJob(IScopedPublisher<ImportedRows> publisher) {
                public void Report(int rows) => publisher.Publish(new ImportedRows(rows));
            }

            public sealed class ImportPanel : IDisposable {
                private readonly IDisposable _listener;
                public int Rows { get; private set; }

                public ImportPanel(IScopedSubscriber<ImportedRows> subscriber) {
                    _listener = subscriber.Subscribe(m => Rows = m.Count);
                }

                public void Dispose() => _listener.Dispose();
            }
            """),
        new("注册、发送和清理的先后顺序", "下面的前两行放入 RegisterTypes，后面放在开始导入的业务方法内。该方法注入 IServiceScopeFactory scopeFactory。ImportPanel 由作用域创建，作用域退出时会调用它的 Dispose。若方法返回后窗口仍要监听，就把作用域保存成窗口字段，窗口关闭时再释放。",
            """
            servicesCollection.AddScoped<ImportJob>();
            servicesCollection.AddScoped<ImportPanel>();

            // 一次导入操作
            using var scope = scopeFactory.CreateScope();
            var panel = scope.ServiceProvider.GetRequiredService<ImportPanel>();
            var job = scope.ServiceProvider.GetRequiredService<ImportJob>();
            job.Report(120);
            System.Diagnostics.Debug.Assert(panel.Rows == 120);
            // 退出方法，scope.Dispose() 释放该次操作创建的服务。
            """),
        new("易错点：明明传了同一个工单号，为什么仍然收不到？", "把上一段获取 job 的代码改为从另一个 scope 解析。调用 Report(120) 后，原面板的 Rows 仍为 0。工单号只能在同一个消息核心内做筛选。两个模块各自调用 CreateScope，即使都写相同的工单号，也没有共用同一个 scope。跨模块传递时可以改为共享带键通道，并选用不重复的工单号。"),
        new("易错点：异步工作仍在运行，作用域已经结束", "普通方法里写 using var scope 再直接 return job.RunAsync()，方法会先释放作用域，操作稍后恢复时可能访问到已关闭的服务。改成 async 方法，并在作用域内 await。作业取消时，也要等在途操作完成清理，不能只取消令牌就立刻释放依赖。",
            """
            // 放在 async Task 方法中，work 是 Func<IServiceProvider, CancellationToken, Task>。
            await using var scope = scopeFactory.CreateAsyncScope();
            await work(scope.ServiceProvider, cancellationToken);
            // 到达这里才会离开作用域，异常路径同样会执行 DisposeAsync。
            """),
        new("看到 Cannot resolve scoped service from root provider 时怎么办？", "先找第一次解析 Scoped 接口的调用点。常见情况是模块的 OnInitialized 直接使用 containerProvider 获取它，或单例构造函数依赖 Scoped 服务。可以注入 IServiceScopeFactory，由具体任务创建作用域。关闭作用域验证只能隐藏当时的提示，可能导致原本应该隔离的对象一直生存到容器退出。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
