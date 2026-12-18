using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("缓冲消息与状态回放")]
[PageRouter<Control, DiDocsPage>(Target = "PipeDocsBufferedPublisher", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(PipeDocsBufferedPublisherViewModel))]
public partial class PipeDocsBufferedPublisherViewModel : ViewModelBase, IDocsArticle, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(PipeDocsBufferedPublisherViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public PipeDocsBufferedPublisherViewModel() { }

    public string PageTitle => "MessagePipe 文档";
    public string Title => "缓冲消息与状态回放";
    public string Breadcrumb => $"开发文档  /  MessagePipe  /  {Title}";
    public string Summary => "设备先上线，操作员随后打开看板。用缓冲消息保存最新状态，看看初次订阅和后续更新分别发生在什么时候。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("使用前先看：谁负责释放？", "IBufferedPublisher 和 IBufferedAsyncPublisher 由容器管理。同步接收端保存 Subscribe 返回的句柄，异步接收端先 await SubscribeAsync，再保存返回的 IDisposable。退订只移除当前监听，不会清空父容器里缓存的最后一条消息。不要为了清缓存去释放共享发布者。"),
        new("什么时候需要缓冲消息？", "设备先进入“待机”，随后变成“运行中”，此时操作员才打开看板，最后设备变成“暂停”。普通订阅只收到“暂停”。缓冲订阅在打开时先收到“运行中”，再收到“暂停”。它只保留最后一个值，没有发布过数据时会等待第一次发布。"),
        new("IBufferedPublisher<T> 保存最新状态", "发布方注入 IBufferedPublisher<T>，接收方注入 IBufferedSubscriber<T>。下面的类把两端放在一起方便观察顺序。文件顶部引入 using MessagePipe;，将 DevicePanel 注册到模块，调用 ReadStates()，结果应为“运行中 → 暂停”。",
            """
            public sealed class DevicePanel(
                IBufferedPublisher<string> publisher, IBufferedSubscriber<string> subscriber) {
                public string ReadStates() {
                    publisher.Publish("待机");
                    publisher.Publish("运行中");

                    // 回放可能在 Subscribe 返回之前发生，先准备好集合。
                    var states = new List<string>();
                    using var listener = subscriber.Subscribe(states.Add);
                    publisher.Publish("暂停");
                    return string.Join(" → ", states);
                }
            }
            """),
        new("IBufferedAsyncSubscriber<T> 等待首次加载", "先发布配方 A，再打开查看器。SubscribeAsync 会等待首次回放的异步回调执行完，再交回 IDisposable。注意 await 的位置。后续再发布配方 B，读取结果是“配方 A → 配方 B”。",
            """
            public sealed class RecipePanel(
                IBufferedAsyncPublisher<string> publisher,
                IBufferedAsyncSubscriber<string> subscriber) {
                public async Task<string> LoadAsync(CancellationToken token) {
                    await publisher.PublishAsync("配方 A", token);
                    var loaded = new List<string>();
                    using var listener = await subscriber.SubscribeAsync((recipe, ct) => {
                        ct.ThrowIfCancellationRequested();
                        loaded.Add(recipe);
                        return ValueTask.CompletedTask;
                    }, token);
                    await publisher.PublishAsync("配方 B", token);
                    return string.Join(" → ", loaded);
                }
            }
            """),
        new("怎样改造扫码看板？", "沿用“父子容器与模块通信”里的 BarcodeScanned。把 Scanner 构造参数换为 IBufferedPublisher<BarcodeScanned>，ScanViewModel 的参数换为 IBufferedSubscriber<BarcodeScanned>。其他 Publish 和 Subscribe 调用保持不变。先扫码再打开页面，确认界面出现刚才的条码。"),
        new("多个工位能否各自保留最新值？", "当前注册的缓冲接口只有消息类型参数。所有工位都发送同一类型时，新的值会覆盖旧的值。可以用业务服务按工位保存状态，或为每台设备单独创建缓冲事件。不要把打印、扣料等命令作为可回放状态。若要求重启后能查到历史记录，需要将数据写入持久存储。"),
        new("运行项目中的示例", "完整代码位于 Common/Scaffold.Messenger/Example。在文件顶部引入 using Scaffold.Messenger.Example;，把下面的调用放在已引用 Scaffold.Messenger 的异步方法中，可在断点处检查返回值。示例会创建独立容器，业务模块直接使用宿主提供的服务。",
            """
            var bufferedPublish = BufferedPublishExample.Run(); // 运行中 → 暂停
            var bufferedAsyncPublish = await BufferedAsyncPublishExample.RunAsync(); // 配方 A → 配方 B
            """),
        new("工作原理：写入缓存、通知在线订阅者、回放给后来者", "以同步通道为例，BufferedMessageBrokerCore<T> 持有最近一次缓冲发布的值，并使用 MessageBrokerCore<T> 发送实时通知。缓冲订阅建立时，有旧值就先回调一次，再加入实时订阅列表。没有旧值就直接等待。异步缓冲使用对应的 AsyncMessageBrokerCore<T>，第一次回调也要等待完成。"),
        new("容易误判的行为：普通实时消息和缓冲回放可以不一致", "当前项目使用 MessagePipe 1.8.2，同一个 T 的默认普通接口和缓冲接口共用底层实时分发。用缓冲端发 A，普通订阅者也可能看到 A。随后用普通端发 B，在线的缓冲订阅者能收到 B，但新加入的缓冲订阅者回放的还是 A，因为普通发布没有写入缓存。对同一份状态请统一用缓冲发布端。",
            """
            // 在独立模块中练习，避免同类型的其他消息干扰实验。
            public sealed record MachineState(string Name);

            public static class ReplayCheck {
                public static string Run(IServiceProvider module) {
                    var buffered = module.GetRequiredService<IBufferedPublisher<MachineState>>();
                    var live = module.GetRequiredService<IPublisher<MachineState>>();
                    var receiver = module.GetRequiredService<IBufferedSubscriber<MachineState>>();
                    var trace = new List<string>();

                    buffered.Publish(new("A"));
                    using var first = receiver.Subscribe(m => trace.Add("先订阅 " + m.Name));
                    live.Publish(new("B"));
                    using var second = receiver.Subscribe(m => trace.Add("后订阅 " + m.Name));
                    return string.Join("、", trace); // 先订阅 A、先订阅 B、后订阅 A
                }
            }
            """),
        new("易错点：回放发生在订阅句柄赋值之前", "如果字段写成 _listener = subscriber.Subscribe(...)，回放代码执行时 _listener 可能仍为 null。不要用 _listener 非空作为首次回调的前提，也不要在回放中直接访问 _listener.Dispose()。先初始化回调要使用的集合、控件状态和本次访问标记。上篇扫码示例改用缓冲接口时，可采用“父子容器与模块通信”末尾的访问标记写法。"),
        new("易错点：第一次异步加载期间刚好又更新了", "实测先缓存 A，让 SubscribeAsync 的首次回调等待，再发布 B，放行首次回调后发布 C，此订阅者可以只看到 A 和 C。首次回放和建立实时监听之间有时间差。不要在回放里长时间读库或等待用户操作。需要每一条变更时，使用带序号的持久记录并按序号补读，缓冲值只能表示最近的状态。"),
        new("易错点：页面已经离开，SubscribeAsync 才返回", "如果进入方法仍在等待首次回放，离开方法可能尚无句柄可释放。把本次页面的 token 传给 SubscribeAsync，离开时取消该 token。等待结束后还要确认本次访问仍有效，过期时立即释放刚得到的句柄。下面方法在 UI 线程开始和恢复执行，页面每次激活使用独立令牌。",
            """
            private IDisposable? _listener;

            private async Task ListenAsync(IBufferedAsyncSubscriber<string> subscriber,
                CancellationToken visitToken) {
                var handle = await subscriber.SubscribeAsync((recipe, token) => {
                    token.ThrowIfCancellationRequested();
                    System.Diagnostics.Debug.WriteLine(recipe);
                    return ValueTask.CompletedTask;
                }, visitToken);

                if (visitToken.IsCancellationRequested) {
                    handle.Dispose();
                    return;
                }
                _listener?.Dispose();
                _listener = handle;
            }
            // 页面离开时先取消本次访问，再释放 _listener 并将其置空。
            """),
        new("缓存还会保存哪些对象？", "消息是引用类型，核心保留对象引用。发布后再改同一个 List 或重复利用字节数组，晚来的订阅者可能读到修改后的内容。需要快照时发布不可变值，或复制可变数组。回放只在当前宿主内有效。用户退出登录时如需清空敏感状态，应发布明确的“已退出”状态，并避免在缓存对象中保存密码或令牌。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
