using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("实例事件与 EventFactory")]
[PageRouter<Control, DiDocsPage>(Target = "PipeDocsEventFactory", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(PipeDocsEventFactoryViewModel))]
public partial class PipeDocsEventFactoryViewModel : ViewModelBase, IDocsArticle, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(PipeDocsEventFactoryViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public PipeDocsEventFactoryViewModel() { }

    public string PageTitle => "MessagePipe 文档";
    public string Title => "实例事件与 EventFactory";
    public string Breadcrumb => $"开发文档  /  MessagePipe  /  {Title}";
    public string Summary => "两个窗口都想发出关闭通知，监听者只关心其中一个。用 EventFactory 创建专属于这个窗口的发布端和订阅端。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("使用前先看：谁负责释放？", "这里发送端和接收端都要管。EventFactory 由容器注入，无需手动释放。CreateEvent 等方法返回的发布者由创建事件的对象持有，事件结束时必须 Dispose。每个监听者还要分别释放自己从 Subscribe 或 await SubscribeAsync 取到的句柄。关闭一个监听窗口只解除该窗口的订阅，不要顺手关闭其他人仍在使用的发布者。"),
        new("按消息类型订阅还是按对象订阅？", "只要设备报警，所有报警页都应该收到，适合按消息类型订阅。只关心某个窗口何时关闭，适合由这个窗口创建并持有一组事件。每次向 EventFactory 请求一组发布者和订阅者，都会得到独立的事件。即使类型相同，第二组发布也不会触发第一组的回调。"),
        new("CreateEvent 创建同步事件", "文件顶部引入 MessagePipe 和 Microsoft.Extensions.DependencyInjection。把下面的类放进模块，在 OnInitialized 调用 EventExample.Run(containerProvider)。圆括号左边的 first 用来发布，firstEvents 用来订阅。第二次创建事件时不用订阅端，所以用下划线忽略它。",
            """
            /// <summary>为两个窗口创建互相独立的关闭事件。</summary>
            public static class EventExample {
                /// <summary>预期返回“窗口 A 关闭”。</summary>
                public static string Run(IServiceProvider module) {
                    var factory = module.GetRequiredService<EventFactory>();
                    var (first, firstEvents) = factory.CreateEvent<string>();
                    using var firstLifetime = first;
                    var (second, _) = factory.CreateEvent<string>();
                    using var secondLifetime = second;

                    // 每次 CreateEvent 都产生独立的发布订阅对。即使消息类型相同，窗口 B 也不会触发 A 的回调。
                    var last = "";
                    using var subscription = firstEvents.Subscribe(text => last = text);
                    first.Publish("窗口 A 关闭");
                    second.Publish("窗口 B 关闭");
                    return last;
                }
            }
            """),
        new("CreateAsyncEvent 等待导出回调", "给业务服务构造函数注入 IServiceProvider module，在异步命令调用 await AsyncEventExample.RunAsync(module)。发布者等待订阅者写完文件名，随后才读取输出。每次导出可拥有独立的事件，多个任务不会写到同一组回调。",
            """
            /// <summary>在单次导出结束时异步写入文件名。</summary>
            public static class AsyncEventExample {
                /// <summary>预期返回“报表.csv”。</summary>
                public static async Task<string> RunAsync(IServiceProvider module, CancellationToken cancellationToken = default) {
                    var factory = module.GetRequiredService<EventFactory>();
                    var (publisher, subscriber) = factory.CreateAsyncEvent<string>();
                    // 发布者负责这组事件的生命周期。导出结束后释放发布者，同时释放订阅句柄。
                    using var lifetime = publisher;
                    using var output = new StringWriter();
                    using var subscription = subscriber.Subscribe(async (fileName, token) => {
                        await output.WriteAsync(fileName.AsMemory(), token);
                    });
                    await publisher.PublishAsync("报表.csv", cancellationToken);
                    return output.ToString();
                }
            }
            """),
        new("CreateBufferedEvent 指定初始值", "连接对象刚创建时就知道初始状态是“未连接”。把它传给工厂，第一次订阅时会立即收到该值。调用 BufferedEventExample.Run(containerProvider)，观察后续“已连接”如何追加到列表。",
            """
            /// <summary>给独立连接事件设置初始状态。</summary>
            public static class BufferedEventExample {
                /// <summary>预期返回“未连接 → 已连接”。</summary>
                public static string Run(IServiceProvider module) {
                    var factory = module.GetRequiredService<EventFactory>();
                    // 初始值会在第一次订阅时立即送达，无需额外发布一条初始化消息。
                    var (publisher, subscriber) = factory.CreateBufferedEvent("未连接");
                    using var lifetime = publisher;
                    var states = new List<string>();
                    using var subscription = subscriber.Subscribe(states.Add);
                    publisher.Publish("已连接");
                    return string.Join(" → ", states);
                }
            }
            """),
        new("CreateBufferedAsyncEvent 恢复任务进度", "初始值是 0%，订阅前已经发布 50%，新订阅者首先收到的就是 50%。等待 SubscribeAsync 返回后再发布 100%。通过 await BufferedAsyncEventExample.RunAsync(module) 检查结果。",
            """
            /// <summary>异步恢复单个下载任务的进度。</summary>
            public static class BufferedAsyncEventExample {
                /// <summary>预期返回“50% → 100%”。</summary>
                public static async Task<string> RunAsync(IServiceProvider module, CancellationToken cancellationToken = default) {
                    var factory = module.GetRequiredService<EventFactory>();
                    var (publisher, subscriber) = factory.CreateBufferedAsyncEvent("0%");
                    using var lifetime = publisher;
                    await publisher.PublishAsync("50%", cancellationToken);

                    // 打开进度窗口时，最新值已经替换初始值。只回放 50%，随后正常接收 100%。
                    var states = new List<string>();
                    using var subscription = await subscriber.SubscribeAsync((state, token) => {
                        token.ThrowIfCancellationRequested();
                        states.Add(state);
                        return ValueTask.CompletedTask;
                    }, cancellationToken);
                    await publisher.PublishAsync("100%", cancellationToken);
                    return string.Join(" → ", states);
                }
            }
            """),
        new("实际窗口怎样分配释放责任？", "窗口保存发布者，只对外提供订阅接口。使用者关闭时释放自己的订阅，窗口销毁时释放发布者。不要在属性 getter 内反复调用 CreateEvent，否则订阅和发布会落在不同的事件上。下面的类型可通过构造函数直接注入 EventFactory。",
            """
            public sealed class ExportWindowEvents : IDisposable {
                private readonly IDisposablePublisher<string> _publisher;
                public ISubscriber<string> Closed { get; }

                public ExportWindowEvents(EventFactory factory) {
                    (_publisher, Closed) = factory.CreateEvent<string>();
                }

                public void NotifyClosed(string fileName) => _publisher.Publish(fileName);
                public void Dispose() => _publisher.Dispose();
            }
            """),
        new("创建原理：为什么同类型事件互相收不到？", "EventFactory.CreateEvent<T>() 每次都会创建一组独立的发布端和订阅端。两端共享本次创建的事件核心。调用方必须把这一对里的订阅端交给监听者。另一处重新 CreateEvent<T>() 得到的是另一组对象，用相同的 T 也不会相互通知。通过 DI 取到的 IPublisher<T> 同样不会自动加入这个实例事件。"),
        new("真正发送一次，并只停止其中一个监听者", "沿用上面的 ExportWindowEvents。事件由导出窗口拥有，日志和状态栏分别获得自己的句柄。先释放状态栏句柄，第二次发送时日志仍能接收。方法退出后先释放日志句柄，最后释放整个事件源。预期日志收到两条，状态栏只收到第一条。",
            """
            public static string VerifyWindowEvents(EventFactory factory) {
                using var window = new ExportWindowEvents(factory);
                var log = new List<string>();
                var status = new List<string>();

                using var logger = window.Closed.Subscribe(log.Add);
                using (var panel = window.Closed.Subscribe(status.Add)) {
                    window.NotifyClosed("A.csv");
                } // panel.Dispose() 只删除这一个监听
                window.NotifyClosed("B.csv");
                return $"日志 {log.Count} 条，状态栏 {status.Count} 条";
            } // logger.Dispose()，然后 window.Dispose() 释放发布者
            """),
        new("易错点：发布者作用域比窗口还短", "在工厂方法里用 using var publisher，再把 subscriber 返回给外部，方法结束时事件源就被关闭。MessagePipe 1.8.2 默认 HandlingSubscribeDisposedPolicy 为 Ignore，关闭后再次订阅有可能看不到异常，只表现为回调始终不执行。把发布者存为拥有事件的对象字段，并在这个对象销毁时统一释放。"),
        new("易错点：订阅者有权关闭全部事件吗？", "只把 ISubscriber<T> 或 IAsyncSubscriber<T> 暴露给其他对象，发布者和释放它的权限留在创建者手中。即使创建者先关闭了事件，接收者仍应按自己的生命周期释放句柄并清理字段。这能避免把旧句柄误当作新窗口的有效订阅。"),
        new("异步事件关闭时，先等什么？", "先阻止新的发布，移除已不需要接收的监听，再请求取消未完成操作。等待自己保存的发送任务和回调依赖的工作结束，最后释放发布者和写入流。Dispose 本身不会自动等待之前启动的异步工作。需要确认完成时使用 await PublishAsync。若回调内部又启动未被等待的任务，关闭代码也无法替它等待。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
