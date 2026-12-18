using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("订阅诊断与 Native AOT")]
[PageRouter<Control, DiDocsPage>(Target = "PipeDocsDiagnostics", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(PipeDocsDiagnosticsViewModel))]
public partial class PipeDocsDiagnosticsViewModel : ViewModelBase, IDocsArticle, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(PipeDocsDiagnosticsViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public PipeDocsDiagnosticsViewModel() { }

    public string PageTitle => "MessagePipe 文档";
    public string Title => "订阅诊断与 Native AOT";
    public string Breadcrumb => $"开发文档  /  MessagePipe  /  {Title}";
    public string Summary => "从订阅数和配置入手，逐项定位收不到、重复收到、跨线程、容器解析失败和发布后才出现的问题。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("使用前先看：谁负责释放？", "只发布消息的普通服务无需清理容器注入的接口。只接收消息的服务要清理每份订阅句柄。既发又收时，按实际持有的资源逐项清理。通过 EventFactory 创建事件还要释放发布者。用 CreateScope 创建的作用域、自己创建的令牌源和输出流，都由各自的创建者负责结束。"),
        new("先确认当前模块拿到的配置", "在模块文件顶部引入 MessagePipe 和 Microsoft.Extensions.DependencyInjection。把下面的类放进项目，在 OnInitialized 方法内调用 OptionsExample.Run(containerProvider)。当前 AddMessenger 的默认值为关闭自动扫描、普通消息单例、请求按作用域创建、异步并行发布。修改已解析的选项不会重建 DI 注册。",
            """
            /// <summary>在子模块查看根容器的消息配置。</summary>
            public static class OptionsExample {
                /// <summary>预期返回“扫描关闭，普通通道 Singleton，请求 Scoped，异步策略 Parallel”。</summary>
                public static string Run(IServiceProvider module) {
                    var options = module.GetRequiredService<MessagePipeOptions>();

                    // AddMessenger 已显式注册各通道及其生命周期。运行中修改选项不能重建 DI 注册。
                    // 自动扫描关闭时，业务处理器和特性引用的过滤器需要在对应模块注册。
                    var scan = options.EnableAutoRegistration ? "扫描开启" : "扫描关闭";
                    return $"{scan}，普通通道 {options.InstanceLifetime}，请求 {options.RequestHandlerLifetime}，异步策略 {options.DefaultAsyncPublishStrategy}";
                }
            }
            """),
        new("怎样判断是否重复订阅？", "调用 SubscriptionCountExample.Run(containerProvider)。独立运行时通常看到 0 → 1 → 0。应用启动后可能已经有其他订阅，所以重点比较调用前后的差值。排查某个页面时，重复打开、离开三次，观察数量是否持续增加。诊断计数覆盖整个宿主，其他模块同时订阅也会改变它。",
            """
            /// <summary>检查子模块退出监听后订阅数是否恢复。</summary>
            public static class SubscriptionCountExample {
                /// <summary>没有其他并发订阅变化时，计数先增加 1，再回到原值，例如 1 → 2 → 1。</summary>
                public static string Run(IServiceProvider module) {
                    var diagnostics = module.GetRequiredService<MessagePipeDiagnosticsInfo>();
                    var subscriber = module.GetRequiredService<ISubscriber<string>>();

                    // 统计覆盖整个 Host。实际应用可能已有订阅，比较操作前后的差值即可。
                    var before = diagnostics.SubscribeCount;
                    int listening;
                    using (subscriber.Subscribe(_ => { })) {
                        listening = diagnostics.SubscribeCount;
                    }
                    return $"{before} → {listening} → {diagnostics.SubscribeCount}";
                }
            }
            """),
        new("发布后完全没有收到", "先在 Subscribe 那一行打断点，确认执行时间早于 Publish。再核对双方使用同一程序集中的消息类型，是否同时带 Async、Singleton、Scoped 或 Buffered，键值是否一致。最后检查是否处于同一个宿主。Scoped 消息还要求同一作用域。若要回放早于订阅的状态，必须用缓冲发布端写入。"),
        new("第一次正常，返回页面后重复执行", "检查构造函数和 OnNavigatedTo 是否都订阅了一次。缓存页面每次进入都会再次执行进入回调。用字段保留订阅，在 OnNavigatedFrom 和 Dispose 中释放，并把字段恢复为 null。using var 写在进入方法内会在方法返回时立即退订。",
            """
            private IDisposable? _subscription;

            // 进入页面时调用，subscriber 和 OnMessage 由当前 ViewModel 提供。
            private void Start() => _subscription ??= subscriber.Subscribe(OnMessage);

            private void Stop() {
                _subscription?.Dispose();
                _subscription = null;
            }
            """),
        new("断点能收到，页面却没有更新", "先查看页面 DataContext 是否就是正在接收消息的 ViewModel。修改普通字段不会自动触发绑定通知，应使用 SetProperty 或可观察属性。设备回调可能在后台线程运行，请通过 Dispatcher.UIThread.Post 切回界面线程，完整写法见“父子容器与模块通信”。"),
        new("Native AOT 发布时应注意哪些类型？", "Common/Scaffold.Messenger/PipeScaffoldExtensions.cs 显式登记消息核心和收发接口，并保留构造函数。业务模块不需要再次调用 AddMessagePipe。使用开放泛型 DI 注册时，消息、键、请求和响应使用引用类型。数值可以作为 record 的属性。下面的 TemperatureReading 是引用类型，Degrees 仍是 double。",
            """
            public sealed record TemperatureReading(string DeviceId, double Degrees);

            public sealed class TemperatureReporter(IPublisher<TemperatureReading> publisher) {
                public void Report(double degrees) =>
                    publisher.Publish(new TemperatureReading("PLC-01", degrees));
            }
            """),
        new("如何验证发布产物？", "在 Windows x64 的仓库根目录执行以下命令，需要本机具备 .NET Native AOT 编译工具链。运行发布目录中的程序，按实际业务路径触发一次发布、订阅和请求。遇到裁剪警告，先看具体类型和方法。MessagePipe 1.8.2 的 StackTraceInfo.GetGroupKey 可能提示 IL2026，涉及诊断堆栈元数据。若运行时报找不到构造函数，还要检查对应服务的显式注册和消息类型。",
            """
            dotnet publish ScaffoldStartup/ScaffoldStartup.csproj -c Release -r win-x64 -p:PublishAot=true
            """, "PowerShell"),
        new("按返回值判断，到底该释放哪个对象？", "GetRequiredService 或构造注入取得的 IPublisher、IAsyncPublisher、ISubscriber、EventFactory 属于容器。Subscribe 返回 IDisposable，交给 using 或保存在字段里。SubscribeAsync 返回等待结果，先 await 得到 IDisposable，再按同样方式处理。PublishAsync 返回 ValueTask，应该等待完成。Invoke 和 InvokeAsync 产生业务结果，没有退订步骤。若业务结果本身是流等资源，还需遵守业务约定。"),
        new("一条消息失踪时，按这四处断点顺序检查", "第一个断点放在创建订阅的地方，确认方法确实执行且没有立即离开 using。第二个放在 Publish 前，记录实际的消息类型、设备键、业务编号。第三个放在过滤器调用 next 的位置，确认条件没有拦截。第四个放在回调赋值处。若前三处都到达但第四处没有执行，再核对接口组、作用域、事件实例以及已释放的订阅。"),
        new("发送成功和业务处理成功怎样区分？", "在发布前、回调开始、回调完成、发布返回四个位置记录同一个业务编号。没有回调记录，可能是键不匹配或当时无人订阅。只有开始没有完成，检查异常和取消。发布已经返回但 UI 未更新，检查 Dispatcher 队列。重要业务需要明确回执时，应使用请求响应或直接等待业务方法的结果。",
            """
            public sealed record ScanTrace(Guid Id, string Code);

            public static class DeliveryCheck {
                public static string Run(IServiceProvider module) {
                    var trace = new List<string>();
                    var subscriber = module.GetRequiredService<ISubscriber<ScanTrace>>();
                    var publisher = module.GetRequiredService<IPublisher<ScanTrace>>();
                    using var subscription = subscriber.Subscribe(m => {
                        trace.Add($"{m.Id} 回调开始");
                        trace.Add($"{m.Id} 已读取 {m.Code}");
                    });

                    var message = new ScanTrace(Guid.NewGuid(), "SN-001");
                    trace.Add($"{message.Id} 发布前");
                    publisher.Publish(message);
                    trace.Add($"{message.Id} 发布返回");
                    return string.Join(Environment.NewLine, trace);
                }
            }
            """),
        new("怎样区分重复发布和重复订阅？", "同一条业务记录被处理两次，先查一共执行了几次 Publish。发布前只记录一次，回调开始记录两次，优先排查重复订阅、两个页面实例或过滤器调用两次 next。发布前也记录了两次，向上检查按钮双击、设备重发和异常后的重试。业务去重用来源稳定的记录编号，不能靠每次发送新建的 Guid 识别同一笔重试。"),
        new("排查关闭后仍在写入的异常", "看到 ObjectDisposedException，先看异常里的对象是输出流、数据库上下文还是服务容器。取消了令牌但没有退订，下一次发布仍可能进入回调。退订但没有等待在途任务，前一次回调可能仍在使用已释放的资源。先停止新的工作，取消并等待进行中的工作，再释放依赖。"),
        new("为什么普通构建正常，Native AOT 才出错？", "DI 遇到开放泛型注册时，要根据调用方请求的类型选择实现及构造函数。裁剪器必须在编译时知道哪些构造函数要保留。PipeScaffoldExtensions.AddBrokers 中 core、broker 和 childBroker 的 Type 参数都标注了 PublicConstructors。脚手架显式传入实现类型，避免依赖启动时全程序集扫描。自行扩展注册时，优先使用泛型 AddSingleton、AddScoped 或直接传 typeof，避免把实现类型仅保存成字符串。"),
        new("发布前建议复查的五个场景", """
            1. 模块 A 发布，模块 B 只收到一次。
            2. 离开页面后不再响应，重新进入后能恢复。
            3. 接收端晚于发送端创建，普通消息与缓冲消息符合预期。
            4. 刻意给处理器传取消令牌或抛出异常，核对错误能传回调用方。
            5. 关闭一个子模块后，其他模块仍能通信。

            用发布目录里的程序复查，避免只验证调试输出。
            """)
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
