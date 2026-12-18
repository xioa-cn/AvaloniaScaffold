using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("消息发布与订阅")]
[PageRouter<Control, DiDocsPage>(Target = "PipeDocsMessenger", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(PipeDocsMessengerViewModel))]
public partial class PipeDocsMessengerViewModel : ViewModelBase, IDocsArticle, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(PipeDocsMessengerViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public PipeDocsMessengerViewModel() { }

    public string PageTitle => "MessagePipe 文档";
    public string Title => "消息发布与订阅";
    public string Breadcrumb => $"开发文档  /  MessagePipe  /  {Title}";
    public string Summary => "从登录成功后更新标题栏开始，说明怎样定义消息、注入 IPublisher 和 ISubscriber、发送通知，并在页面关闭时取消订阅。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("使用前先看：谁负责释放？", "发送端通过构造函数拿到的 IPublisher<T> 由容器管理，调用 Publish 后不用 Dispose。接收端每调用一次 Subscribe，就得到一份独立的 IDisposable。谁建立订阅，谁保存这个句柄并在不再接收时释放。释放的是句柄，不是注入的 ISubscriber<T>。本例由 LoginHeader.Dispose 退订，容器释放它创建的 LoginHeader 单例时会调用这个方法。"),
        new("什么时候需要发布消息？", "登录服务取得用户名后，标题栏要更新文字，操作日志也要记录登录。让这两个对象分别订阅 UserLoggedIn，登录服务只需发布一次。当前进程内已经订阅该类型的对象都会收到。若只想调用一个服务并取得返回值，可直接调用它的方法，或参阅“请求处理与返回结果”。"),
        new("宿主在哪里注册 MessagePipe？", "ScaffoldStartup/Program.cs 已调用 AddMessenger()。它在 AddSharedService() 前登记消息服务，模块创建子容器时就能使用。已有业务模块不用重复调用。若模块无法识别 using MessagePipe，请检查项目是否直接或间接引用了 Common/Scaffold.Messenger/Scaffold.Messenger.csproj。下面摘出启动链中的相关调用。",
            """
            // 文件顶部引入 using Scaffold.Messenger;
            .AddDispatcherHelper()
            .AddMessenger()
            .AddBackgroundWork()
            // 其余注册保持原样
            .AddProjectModule(ModuleCollection.AddLocatorModules)
            .AddUsingModule()
            .AddSharedService()
            .BuildHostAndOpenChild();
            """),
        new("第一步，定义登录消息", "新建 UserLoggedIn.cs。record 的构造参数会生成同名属性，接收方可以通过 message.UserName 读取用户名。把消息放到收发双方都能引用的项目里。两个项目各自声明一个同名 record 会得到两个不同的类型。",
            """
            namespace Demo.Login;

            public sealed record UserLoggedIn(string UserName);
            """),
        new("第二步，订阅消息", "新建 LoginHeader.cs。容器创建 LoginHeader 时，会把 ISubscriber<UserLoggedIn> 传给构造函数。Subscribe 括号里的函数在每次收到消息时执行，message 就是发布方传入的对象。保存 Subscribe 返回的 IDisposable，便于以后停止接收。",
            """
            using MessagePipe;

            namespace Demo.Login;

            public sealed class LoginHeader : IDisposable {
                private readonly IDisposable _subscription;
                public string UserName { get; private set; } = "未登录";

                public LoginHeader(ISubscriber<UserLoggedIn> subscriber) {
                    _subscription = subscriber.Subscribe(message => {
                        UserName = message.UserName;
                    });
                }

                public void Dispose() => _subscription.Dispose();
            }
            """),
        new("第三步，登录成功后发布", "新建 LoginService.cs。构造函数中的 IPublisher<UserLoggedIn> 与订阅者使用相同的消息类型。验证成功后调用 OnLoginSucceeded，传入要显示的用户名。同步 Publish 会在当前线程执行回调，回调完成后才返回。",
            """
            using MessagePipe;

            namespace Demo.Login;

            public sealed class LoginService(IPublisher<UserLoggedIn> publisher) {
                public void OnLoginSucceeded(string userName) {
                    publisher.Publish(new UserLoggedIn(userName));
                }
            }
            """),
        new("第四步，在模块中注册业务类", "在模块类顶部引入 Demo.Login 和 Microsoft.Extensions.DependencyInjection。把下面两行加到已有 RegisterTypes 方法中，保留模块原有的生成注册调用。这里只登记服务，LoginHeader 的构造函数还没有执行。",
            """
            servicesCollection.AddSingleton<LoginHeader>();
            servicesCollection.AddSingleton<LoginService>();
            """),
        new("第五步，验证是否收到通知", "把下面的验证代码临时放入该模块的 OnInitialized(IServiceProvider containerProvider) 方法。先解析 LoginHeader 建立订阅，再解析 LoginService 发布，最后在断点中查看 header.UserName。验证完移除模拟登录调用，实际项目由登录成功后的代码触发。",
            """
            var header = containerProvider.GetRequiredService<LoginHeader>();
            var login = containerProvider.GetRequiredService<LoginService>();

            login.OnLoginSucceeded("张三");
            System.Diagnostics.Debug.Assert(header.UserName == "张三");
            """),
        new("为什么把两行调换后没有收到？", "如果先调用 OnLoginSucceeded 再首次创建 LoginHeader，发布时还没有这条订阅，用户名会保持“未登录”。普通消息只交给当时的订阅者。页面打开后还要读取最新状态时，请参阅“缓冲消息与状态回放”。上面的普通属性便于观察结果，Avalonia 页面刷新和线程切换见“父子容器与模块通信”。"),
        new("运行项目中的示例", "完整代码位于 Common/Scaffold.Messenger/Example。在文件顶部引入 using Scaffold.Messenger.Example;，把下面的调用放在已引用 Scaffold.Messenger 的普通方法中，可在断点处检查返回值。示例会创建独立容器，业务模块直接使用宿主提供的服务。",
            """
            var loginNotification = LoginNotificationExample.Run(); // 张三
            """),
        new("发送原理：从 Publish 到标题栏一共做了什么？", """
            1. 容器第一次创建 LoginHeader，把 ISubscriber<UserLoggedIn> 交给它。
            2. Subscribe 将匿名函数包装成消息处理器，登记到 MessageBrokerCore<UserLoggedIn> 的订阅列表中，返回这次登记的句柄。
            3. 登录服务调用 Publish，MessageBroker<UserLoggedIn> 把对象交给同一个 Core。
            4. Core 在调用 Publish 的线程上调用仍在监听的处理器。
            5. 回调把 UserName 改成张三，Publish 才返回。

            普通消息没有离线队列，没有订阅者时调用也会正常结束。
            """),
        new("动手验证：发三次，为什么一个人收两次、另一个人收一次？", "把下面的方法放进一个服务，在模块初始化或调试命令里传入当前模块的 IServiceProvider。两份订阅可以分别停止。第二次发布时，标题栏已退订，日志仍在。第三次发布时两份订阅都已结束。若中途发生异常，两层 using 也会按相反顺序释放。",
            """
            public static string TraceLogin(IServiceProvider module) {
                var sender = module.GetRequiredService<IPublisher<UserLoggedIn>>();
                var receiver = module.GetRequiredService<ISubscriber<UserLoggedIn>>();
                var trace = new List<string>();

                using (var log = receiver.Subscribe(m => trace.Add("日志 " + m.UserName))) {
                    using (var header = receiver.Subscribe(m => trace.Add("标题 " + m.UserName))) {
                        sender.Publish(new UserLoggedIn("张三")); // 两人收到
                    } // 自动调用 header.Dispose()
                    sender.Publish(new UserLoggedIn("李四"));     // 只有日志收到
                } // 自动调用 log.Dispose()
                sender.Publish(new UserLoggedIn("王五"));         // 本方法的两份订阅均已结束
                return string.Join("、", trace);
            }
            """),
        new("易错点：方法刚返回，订阅就失效了", "using var 在当前代码块结束时释放。把它写进构造函数、OnNavigatedTo 或 Start 方法，等真正扫码或登录时，监听已经结束。只在方法里收发一次的演示才适合这样写。长期监听用字段，Start 防止重复登记，Stop 先清空字段再释放，之后还能重新进入。",
            """
            public sealed class LoginListener(ISubscriber<UserLoggedIn> subscriber) : IDisposable {
                private IDisposable? _listener;
                public string? LastUser { get; private set; }

                // 在页面的进入和离开回调中分别调用 Start 和 Stop。
                public void Start() => _listener ??= subscriber.Subscribe(m => LastUser = m.UserName);

                public void Stop() {
                    var old = _listener;
                    _listener = null;
                    old?.Dispose();
                }

                public void Dispose() => Stop();
            }
            """),
        new("容易漏掉的引用：关闭窗口为什么还在收消息？", "消息核心持有回调，回调如果访问当前 ViewModel 的属性，又会持有这个 ViewModel。窗口从视觉树移除后，根容器仍可能通过这条引用找到它。只把字段赋成 null 或调用 GC.Collect 不能解除登记。必须先取得旧句柄并调用 Dispose。不要在每次登录时覆盖同一个字段，否则之前的句柄会丢失。"),
        new("同步回调抛错，会影响谁？", "用三个订阅者做实验，第二个抛出 FormatException。MessagePipe 1.8.2 中，异常会回到 Publish 调用处，在异常之后还没有执行的同步回调不会继续。已经完成的修改不会回滚。独立的日志订阅如果失败，应在它自己的回调内处理可恢复的异常并记录原因。不要在外层一遇到异常就重发整条消息，否则已完成的操作可能执行两次。"),
        new("注意线程和重复发送", "回调里写大文件会拖慢发布方，在 UI 线程发布时窗口也会等待。需要等待 I/O 时，请用异步收发接口。不要在 UserLoggedIn 的回调内无条件再次发布 UserLoggedIn，它会在当前调用返回前再次进入回调。确实需要通知下一步时，可以定义另一种消息，并检查业务状态是否已经处理过。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
