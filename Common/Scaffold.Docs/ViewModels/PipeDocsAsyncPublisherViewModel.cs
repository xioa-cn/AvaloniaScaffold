using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("异步发布与按键订阅")]
[PageRouter<Control, DiDocsPage>(Target = "PipeDocsAsyncPublisher", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(PipeDocsAsyncPublisherViewModel))]
public partial class PipeDocsAsyncPublisherViewModel : ViewModelBase, IDocsArticle, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(PipeDocsAsyncPublisherViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public PipeDocsAsyncPublisherViewModel() { }

    public string PageTitle => "MessagePipe 文档";
    public string Title => "异步发布与按键订阅";
    public string Breadcrumb => $"开发文档  /  MessagePipe  /  {Title}";
    public string Summary => "先决定谁应该收到，再决定发布方要不要等待。用工位计数、工单记录和设备报警练习这两个选择。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("使用前先看：谁负责释放？", "容器注入的 IAsyncPublisher 和 IAsyncSubscriber 由容器管理。普通异步订阅仍用 Subscribe，立即返回 IDisposable。用字段或 using 保存它，结束监听时 Dispose。await PublishAsync 等待的是这次发送，既不会自动退订，也不会代替你清理自己创建的 CancellationTokenSource。"),
        new("怎样选择发布和订阅接口？", "先决定谁接收，再决定是否要等待处理结束。所有订阅者都要收到时，接口只写消息类型 T。按设备或工位筛选时，写 TKey 和 T 两个类型。回调需要等待写文件或网络操作时，收发双方都选 Async 接口。以下各类可分别放在模块项目中，文件顶部引入 using MessagePipe;。"),
        new("IPublisher<TKey, T> 按工位发布", "第一个 string 表示用工位名选择接收方，CountChanged 是实际传递的数据。Subscribe 的第一个参数和 Publish 的第一个参数必须匹配。运行后装配工位收到 8，包装工位的 12 不会改写这个结果。这里的键与依赖注入的服务键无关。",
            """
            public sealed record CountChanged(int Count);

            public sealed class StationCounter(
                IPublisher<string, CountChanged> publisher,
                ISubscriber<string, CountChanged> subscriber) {
                public int ReadAssemblyCount() {
                    var count = 0;
                    using var listener = subscriber.Subscribe("装配", item => count = item.Count);
                    publisher.Publish("装配", new CountChanged(8));
                    publisher.Publish("包装", new CountChanged(12));
                    return count;
                }
            }
            """),
        new("IAsyncPublisher<T> 等待异步写入", "普通 Subscribe 的 Action 回调不能让发布者等待异步写入。这里改用 IAsyncSubscriber，回调的第二个参数是发布时传入的取消令牌。调用 await PublishAsync 后再读取结果，就能得到“工单 A17 已完成”。示例用 StringWriter 模拟写文件。",
            """
            public sealed record OrderFinished(string Number);

            public sealed class OrderLog(
                IAsyncPublisher<OrderFinished> publisher,
                IAsyncSubscriber<OrderFinished> subscriber) {
                public async Task<string> WriteAsync(CancellationToken cancellationToken) {
                    using var output = new StringWriter();
                    using var listener = subscriber.Subscribe(async (order, token) => {
                        await output.WriteAsync($"工单 {order.Number} 已完成".AsMemory(), token);
                    });
                    await publisher.PublishAsync(new OrderFinished("A17"), cancellationToken);
                    return output.ToString();
                }
            }
            """),
        new("IAsyncPublisher<TKey, T> 按设备异步记录报警", "采集模块只注入发布端，记录模块只注入订阅端。把 DeviceAlarm 定义放到双方共享的项目。Listen 返回的订阅句柄由调用方保存，退出监听时先释放它，再关闭输出流。",
            """
            public sealed record DeviceAlarm(string Description);

            public sealed class DeviceMonitor(IAsyncPublisher<string, DeviceAlarm> publisher) {
                public ValueTask ReportAsync(string id, string text, CancellationToken token) =>
                    publisher.PublishAsync(id, new DeviceAlarm(text), token);
            }

            public sealed class AlarmRecorder(IAsyncSubscriber<string, DeviceAlarm> subscriber) {
                public IDisposable Listen(string id, TextWriter output) =>
                    subscriber.Subscribe(id, async (alarm, token) => {
                        var line = $"[{id}] {alarm.Description}";
                        await output.WriteLineAsync(line.AsMemory(), token);
                    });
            }
            """),
        new("怎样验证设备编号和取消令牌？", "先在同一模块练习，注册 DeviceMonitor 和 AlarmRecorder 后，通过构造函数取得 monitor 和 recorder。下面放在异步命令中。第一条报警没有匹配的订阅，第二条会写入“[PLC-01] 温度过高”。三秒到期会请求取消，实际写入操作也需要支持取消。",
            """
            using var output = new StringWriter();
            using var listener = recorder.Listen("PLC-01", output);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));

            await monitor.ReportAsync("PLC-02", "压力过低", timeout.Token);
            await monitor.ReportAsync("PLC-01", "温度过高", timeout.Token);
            var result = output.ToString().TrimEnd();
            """),
        new("多个订阅者按什么顺序处理？", "默认 Parallel 允许不同异步回调重叠执行。多个回调共用一个不能并发写入的对象时，可把工单示例中的发布行替换为下面的 Sequential 调用，逐个等待本次发布的订阅者。两个调用方同时执行 PublishAsync，仍然可能并发。需要捕获异步处理异常时，在 await 所在的命令中处理。",
            """
            await publisher.PublishAsync(new OrderFinished("A17"),
                AsyncPublishStrategy.Sequential, cancellationToken);
            """),
        new("运行项目中的示例", "完整代码位于 Common/Scaffold.Messenger/Example。在文件顶部引入 using Scaffold.Messenger.Example;，把下面的调用放在已引用 Scaffold.Messenger 的异步方法中，可在断点处检查返回值。示例会创建独立容器，业务模块直接使用宿主提供的服务。",
            """
            var keyedPublish = KeyedPublishExample.Run(); // 已完成 8 件
            var asyncPublish = await AsyncPublishExample.RunAsync(); // 工单 A17 已完成
            var deviceAlarm = await DeviceAlarmExample.RunAsync(); // [PLC-01] 温度过高
            """),
        new("发送原理：以 PLC-01 的一次报警为例", "ReportAsync 先创建 DeviceAlarm，然后调用 PublishAsync(id, message, token)。IAsyncPublisher<string, DeviceAlarm> 选择带键的异步消息核心，id 再选出这一组订阅者。匹配到的回调收到 message 和 token，不会额外收到 id，因此 AlarmRecorder.Listen 在建立订阅时把 id 保存在闭包中。没有这个键的订阅者时，发送可以正常完成，不能用是否抛异常判断有无人接收。"),
        new("从按钮到发送完成，参数是怎样传下去的？", "把这个类注册为模块服务。测试时传入 PLC-01 和一条报警，方法会先监听、后发布、等待写入，再返回记录。若需要长期监听，把 Listen 移到页面进入方法，将返回值保存为字段，发送按钮里只保留 ReportAsync。每按一次按钮就多订阅一次，会让同一条报警重复写入。",
            """
            public sealed class AlarmTest(DeviceMonitor monitor, AlarmRecorder recorder) {
                public async Task<string> SendAsync(string deviceId, string text, CancellationToken token) {
                    var key = deviceId.Trim().ToUpperInvariant();
                    using var log = new StringWriter();
                    using var listener = recorder.Listen(key, log);
                    await monitor.ReportAsync(key, text, token);
                    return log.ToString().TrimEnd();
                }
            }
            """),
        new("Publish、PublishAsync 和后台线程有什么关系？", "IPublisher 的 Publish 直接调用同步处理器。IAsyncPublisher 上也有 Publish，它不提供等待全部异步处理结束的返回值。需要等待写入、处理失败或确认完成时，用 await PublishAsync。异步方法在第一次真正挂起前仍可能占用发送线程。不要在 UI 线程用 .Wait() 或 .Result 阻塞等待需要回到 UI 线程的处理器。"),
        new("异常实验：并行失败时，另一个任务可能还在写入", "在 1.8.2 中让 A 延迟后抛异常，让 B 更晚完成。Sequential 的 A 失败时，B 没有开始。Parallel 可能先启动 A 和 B，发送方已捕获 A 的异常时，B 仍可能在运行。此时不要立即销毁 B 使用的输出流或复用同一缓冲区。要求每个任务都明确报告成败时，分别收集每个处理结果，或使用明确的任务协调逻辑。"),
        new("取消不等于退订，退订也不等于取消", "取消令牌只是把取消意图送给处理器。即使发送前 token 已取消，不检查它的回调仍可能运行。停止接收新消息要 Dispose 订阅。终止已启动的工作还需让处理器观察令牌。下面把页面关闭信号和每次发送的 token 合并，让两者都能请求停止写入。",
            """
            public sealed class AlarmListener : IDisposable {
                private readonly CancellationTokenSource _stopPage = new();
                private readonly IDisposable _listener;

                public AlarmListener(IAsyncSubscriber<string, DeviceAlarm> subscriber, TextWriter output) {
                    var pageToken = _stopPage.Token;
                    _listener = subscriber.Subscribe("PLC-01", async (alarm, senderToken) => {
                        using var linked = CancellationTokenSource.CreateLinkedTokenSource(pageToken, senderToken);
                        linked.Token.ThrowIfCancellationRequested();
                        await output.WriteLineAsync(alarm.Description.AsMemory(), linked.Token);
                    });
                }

                private bool _disposed;
                public void Dispose() {
                    if (_disposed) return; // 由页面在 UI 线程关闭
                    _disposed = true;
                    _listener.Dispose();   // 不再接收新报警
                    try { _stopPage.Cancel(); } // 通知正在处理的回调停止
                    finally { _stopPage.Dispose(); }
                    // output 由调用方管理，等待在途写入结束后再关闭。
                }
            }
            """),
        new("易错点：设备编号看起来一样却不匹配", "打印带括号的键和长度，例如 [PLC-01 ] 长度 7，而 [PLC-01] 长度 6。两边同时执行 Trim 和统一大小写，再用同一个键订阅和发布。Subscribe(\"*\") 只会订阅字面值星号。确实要监听全部设备时，可改用无键接口，将设备编号加入消息内容。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
