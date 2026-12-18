using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("单例消息与跨模块订阅")]
[PageRouter<Control, DiDocsPage>(Target = "PipeDocsSingletonPublisher", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(PipeDocsSingletonPublisherViewModel))]
public partial class PipeDocsSingletonPublisherViewModel : ViewModelBase, IDocsArticle, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(PipeDocsSingletonPublisherViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public PipeDocsSingletonPublisherViewModel() { }

    public string PageTitle => "MessagePipe 文档";
    public string Title => "单例消息与跨模块订阅";
    public string Breadcrumb => $"开发文档  /  MessagePipe  /  {Title}";
    public string Summary => "同一个 Host 中可以有多套同类型的消息通道。通过班次、作业、产线和相机四个例子，学会让收发双方选中同一套通道。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("使用前先看：谁负责释放？", "单例发布端和订阅端接口由容器管理，不要手动 Dispose 它们。订阅句柄的寿命由订阅者决定。页面只监听到关闭，就在离开时解除订阅。整个模块都需要监听，就由模块服务保存句柄并实现 IDisposable。释放一次作业的作用域不会代替单例订阅者退订。"),
        new("普通消息和单例消息有什么区别？", "AddMessenger 登记的普通消息已经可以在同一宿主的模块间传递。ISingletonPublisher 和 ISingletonSubscriber 另外使用一套单例消息核心。同一条消息要在收发两端选择同一组接口。若只为跨模块通信，使用普通的 IPublisher 和 ISubscriber 即可。"),
        new("怎样运行下面的代码？", "把要练习的示例类放到业务模块的新文件，文件顶部引入 MessagePipe 和 Microsoft.Extensions.DependencyInjection。示例方法中的 module 是模块的 IServiceProvider，可以从模块 OnInitialized 参数取得。异步方法也可以在注入了 IServiceProvider 的异步命令中调用。",
            """
            // 模块 OnInitialized(IServiceProvider containerProvider) 内
            var shift = SingletonPublishExample.Run(containerProvider);
            // 在断点中检查 shift，应为“夜班”。
            """),
        new("ISingletonPublisher<T> 发布班次变更", "订阅 ISingletonSubscriber<string>，先从单例通道发“夜班”，再从普通通道发“普通消息”。最终仍显示“夜班”。实际项目中建议使用 ShiftChanged 等业务消息类型，避免多个模块的普通文本碰巧使用同一组接口。",
            """
            /// <summary>跨模块广播班次切换。</summary>
            public static class SingletonPublishExample {
                /// <summary>预期返回“夜班”。</summary>
                public static string Run(IServiceProvider module) {
                    var currentShift = "白班";
                    var subscriber = module.GetRequiredService<ISingletonSubscriber<string>>();
                    using var subscription = subscriber.Subscribe(shift => currentShift = shift);

                    // 单例通道有独立的消息核心，两端都要选用 ISingleton 接口。
                    module.GetRequiredService<ISingletonPublisher<string>>().Publish("夜班");
                    module.GetRequiredService<IPublisher<string>>().Publish("普通消息");
                    return currentShift;
                }
            }
            """),
        new("ISingletonAsyncPublisher<T> 汇总作业记录", "日志订阅在循环前创建。作业 A 和 B 各自创建并释放一个作用域，但它们使用相同的单例消息核心。每次等待发布完成后才结束本次作用域。运行 SingletonAsyncPublishExample.RunAsync(module) 会依次收到两条记录。",
            """
            /// <summary>多个作业作用域共用同一份异步日志订阅。</summary>
            public static class SingletonAsyncPublishExample {
                /// <summary>预期返回“作业 A、作业 B”。</summary>
                public static async Task<string> RunAsync(IServiceProvider module, CancellationToken cancellationToken = default) {
                    var subscriber = module.GetRequiredService<ISingletonAsyncSubscriber<string>>();
                    var entries = new List<string>();
                    using var subscription = subscriber.Subscribe((job, token) => {
                        token.ThrowIfCancellationRequested();
                        entries.Add(job);
                        return ValueTask.CompletedTask;
                    });

                    // 每个作业有自己的作用域，释放作业作用域不会结束日志模块中的单例订阅。
                    foreach (var name in new[] { "作业 A", "作业 B" }) {
                        using var scope = module.CreateScope();
                        var publisher = scope.ServiceProvider.GetRequiredService<ISingletonAsyncPublisher<string>>();
                        await publisher.PublishAsync(name, cancellationToken);
                    }
                    return string.Join("、", entries);
                }
            }
            """),
        new("ISingletonPublisher<TKey, T> 按产线订阅", "产线编号是键，停机原因是消息。看板订阅 L1，发布 L2 时文字保持不变。实际使用时把发布端注入产线服务，把订阅端注入看板，双方共用同一份产线编号。",
            """
            /// <summary>跨模块按产线编号广播停机原因。</summary>
            public static class SingletonKeyedPublishExample {
                /// <summary>预期返回“一号线缺料”。</summary>
                public static string Run(IServiceProvider module) {
                    var publisher = module.GetRequiredService<ISingletonPublisher<string, string>>();
                    var subscriber = module.GetRequiredService<ISingletonSubscriber<string, string>>();

                    // 同一 Host 的模块共享单例通道，产线键决定消息发给哪个看板。
                    var text = "";
                    using var subscription = subscriber.Subscribe("L1", reason => text = $"一号线{reason}");
                    publisher.Publish("L1", "缺料");
                    publisher.Publish("L2", "检修");
                    return text;
                }
            }
            """),
        new("ISingletonAsyncPublisher<TKey, T> 异步记录检测结果", "只有 CAM-2 的结果会写入。订阅回调里的 token 由 PublishAsync 传入，取消时应传给后续的写入操作。用 await SingletonKeyedAsyncPublishExample.RunAsync(module) 取得结果。",
            """
            /// <summary>按相机编号异步记录检测结果。</summary>
            public static class SingletonKeyedAsyncPublishExample {
                /// <summary>预期返回“相机 2 检测合格”。</summary>
                public static async Task<string> RunAsync(IServiceProvider module, CancellationToken cancellationToken = default) {
                    var publisher = module.GetRequiredService<ISingletonAsyncPublisher<string, string>>();
                    var subscriber = module.GetRequiredService<ISingletonAsyncSubscriber<string, string>>();
                    using var log = new StringWriter();

                    // 当前订阅只记录 CAM-2，回调中的 token 来自对应的 PublishAsync 调用。
                    using var subscription = subscriber.Subscribe("CAM-2", async (result, token) => {
                        await log.WriteAsync($"相机 2 检测{result}".AsMemory(), token);
                    });
                    await publisher.PublishAsync("CAM-1", "异常", cancellationToken);
                    await publisher.PublishAsync("CAM-2", "合格", cancellationToken);
                    return log.ToString();
                }
            }
            """),
        new("怎样确认两个子模块使用了同一份订阅？", "在看板模块先订阅，在产线模块发布，确认看板回调只触发一次。子容器中的接口对象可以不同，它们内部使用父容器管理的同一个消息核心。另一个独立宿主有自己的订阅列表。完整的跨容器验证示例见 Common/Scaffold.Messenger/Example/Singleton。"),
        new("单例核心按什么区分？", "以 ISingletonPublisher<string, Alarm> 为例。两个泛型参数确定键和消息类型，根容器中对应的核心是 SingletonMessageBrokerCore<string, Alarm>。子模块解析出的 ChildSingletonBroker 也从父容器取这个核心。发布时传入的 L1 再把消息限定到这一条产线。更换 Host、接口组、泛型参数或键，都会影响消息能否到达。"),
        new("为什么默认也是单例，换一个接口却收不到？", "生命周期只说明同一个注册在容器中怎样复用。默认同步通道使用 MessageBrokerCore<T>，显式单例通道使用 SingletonMessageBrokerCore<T>。两份订阅列表各自维护。已有业务若用 IPublisher<T>，仅把接收端改成 ISingletonSubscriber<T> 就会失配。迁移时同时修改发送、订阅两端，检查异步和带键的重载。"),
        new("从哪个方法开始监听？", "下面把班次监听放在常驻服务中。构造函数只接收依赖，Start 由模块初始化时调用。服务以单例注册后，第二次解析仍是原来的实例。示例假定 Start 和 Dispose 由模块在同一线程串行调用。若多个线程能同时 Start，应当加锁保护注册和解除操作。",
            """
            public sealed record ShiftChanged(string Name);

            public sealed class ShiftListener(ISingletonSubscriber<ShiftChanged> receiver) : IDisposable {
                private IDisposable? _subscription;
                public string Current { get; private set; } = "未知";

                public void Start() {
                    _subscription ??= receiver.Subscribe(shift => Current = shift.Name);
                }

                public void Dispose() {
                    _subscription?.Dispose();
                    _subscription = null;
                }
            }
            """),
        new("把监听和发送放到不同模块", "在看板模块 RegisterTypes 注册 ShiftListener，再在它的 OnInitialized 主动解析并启动。生产模块用同一份 ShiftChanged 类型，在班次真的切换后发送。若模块启动先后不固定，不要依赖生产模块初始化时的一次通知来设置初始值，可以先查询当前班次。",
            """
            // 看板模块 RegisterTypes
            servicesCollection.AddSingleton<ShiftListener>();

            // 看板模块 OnInitialized
            containerProvider.GetRequiredService<ShiftListener>().Start();

            // 生产模块的换班方法内，publisher 为注入的 ISingletonPublisher<ShiftChanged>
            publisher.Publish(new ShiftChanged("夜班"));
            """),
        new("故障复现：一个班次变化为什么记录了十次？", "在同一次测试中，让十个作业分别调用 Subscribe 却不保留返回值。每个作业即使结束，对共享核心的登记仍可能存在，一次发布就会触发多份回调。若工作只需监听一次，使用局部 using。若全部作业共用一个监听器，像上面的 ShiftListener 一样由常驻服务建立一次。用 SubscribeCount 比较每轮作业前后的差值。"),
        new("不要把已释放的对象留在回调里", "单例回调如果捕获某次作业的数据库上下文或写入流，作业退出后再次收到消息就可能抛 ObjectDisposedException。需要按次使用仓储时，注入 IServiceScopeFactory，在异步回调里为每次处理创建作用域，等待保存结束再释放。多个线程可以同时发布，单例不会自动把写入操作排成队列。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
