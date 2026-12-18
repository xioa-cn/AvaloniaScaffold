using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("父子容器与模块通信")]
[PageRouter<Control, DiDocsPage>(Target = "PipeDocsModule", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(PipeDocsModuleViewModel))]
public partial class PipeDocsModuleViewModel : ViewModelBase, IDocsArticle, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(PipeDocsModuleViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public PipeDocsModuleViewModel() { }

    public string PageTitle => "MessagePipe 文档";
    public string Title => "父子容器与模块通信";
    public string Breadcrumb => $"开发文档  /  MessagePipe  /  {Title}";
    public string Summary => "以扫码后刷新看板为例，分别在采集模块和显示模块注册服务，让两个模块通过同一份消息定义通信。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("使用前先看：谁负责释放？", "Scanner 只使用容器提供的 IPublisher，不用手动清理发布端。ScanViewModel 拥有订阅句柄，页面离开时停止监听，重新进入时再建立，销毁时再做一次兜底清理。模块由宿主管理，不能为了退出一个页面而释放根容器、子容器或共享消息核心。"),
        new("先确定代码放在哪里", "以下用采集和看板两个模块。共同的消息放到双方都引用的契约项目，采集模块只负责发布，看板模块只负责订阅。没有契约项目时可以先把这三个类放进同一个业务模块练习。下文统一使用 Demo.Scan 命名空间，放入自己的命名空间时要同步调整 using。"),
        new("检查项目引用和启动入口", "在 IDE 中给用到 MessagePipe 的模块添加 Scaffold.Messenger 项目引用。已通过 Scaffold.ConnectionLayer 引入的项目，若能解析 using MessagePipe 就无需重复添加。ScaffoldStartup/Program.cs 已经按下面的顺序注册。这里省略了日志、配置等其他调用，保留原来的启动链即可。", """
            // ScaffoldStartup/Program.cs 中的关键顺序
            .AddMessenger()           // 先登记消息服务和要共享的内容
            // ... 其他服务和模块注册
            .AddSharedService()       // 汇总并封存本次 Host 的注册
            .BuildHostAndOpenChild(); // 随后由框架构建各模块的子容器
            """),
        new("1. 共用一份消息定义", "新建 BarcodeScanned.cs。消息名用过去式说明已经发生的事。Code 是条码，Station 是工位。把这个文件只放在一处，两端引用同一个类型。两个模块各写一个同名 record 仍然是两种不同的消息。", """
            namespace Demo.Scan;

            public sealed record BarcodeScanned(string Station, string Code);
            """),
        new("2. 采集模块发布", "新建 Scanner.cs。构造函数中的 IPublisher 由容器提供。设备回调拿到条码后调用 Accept，发布前先去除无效输入。发布者无需知道看板有没有打开，也不用查找另一个模块的容器。", """
            using MessagePipe;

            namespace Demo.Scan;

            public sealed class Scanner(IPublisher<BarcodeScanned> publisher) {
                public void Accept(string raw) {
                    if (string.IsNullOrWhiteSpace(raw)) return;
                    publisher.Publish(new BarcodeScanned("入口", raw.Trim()));
                }
            }
            """),
        new("3. 看板模块接收并刷新界面", "把下面类作为练习页面的 ViewModel，或把字段、构造参数和方法合并进现有的路由 ViewModel。页面需要引用 Scaffold.Mvvm。SetProperty 会通知绑定刷新，Dispatcher.UIThread.Post 把后台设备线程收到的数据交给 UI 线程。进入页面才订阅，离开页面就停止接收。", """
            using Avalonia.Threading;
            using MessagePipe;
            using Scaffold.Mvvm.Mvvm;
            using Scaffold.Mvvm.Navigation;

            namespace Demo.Scan;

            public sealed class ScanViewModel(ISubscriber<BarcodeScanned> subscriber)
                : ViewModelBase, INavigationAware, IDisposable {
                private IDisposable? _subscription;
                private string _lastCode = "等待扫码";
                public string LastCode {
                    get => _lastCode;
                    private set => SetProperty(ref _lastCode, value);
                }

                public bool IsNavigationTarget(NavigationContext context) => true;

                public void OnNavigatedTo(NavigationContext context) {
                    _subscription ??= subscriber.Subscribe(scan => {
                        Dispatcher.UIThread.Post(() => {
                            if (_subscription != null) LastCode = $"{scan.Station} · {scan.Code}";
                        });
                    });
                }

                public void OnNavigatedFrom(NavigationContext context) => Dispose();

                public void Dispose() {
                    _subscription?.Dispose();
                    _subscription = null;
                }
            }
            """),
        new("4. 让容器创建收发双方", "将两行分别放到对应模块已有的 RegisterTypes(IServiceCollection servicesCollection) 方法里。文件顶部引入 Demo.Scan 和 Microsoft.Extensions.DependencyInjection。如果沿用已有的 [PageRouter] 和 [ScaffoldConstructor] 页面，保留生成的带键注册，只把订阅逻辑合并到已有 ViewModel，跳过第二行。普通 AddSingleton 只负责构造对象，不会替你注册页面路由。", """
            // 采集模块的 RegisterTypes
            servicesCollection.AddSingleton<Scanner>();

            // 看板模块的 RegisterTypes，仅适用于手动创建页面并设置 DataContext 的情况
            servicesCollection.AddSingleton<ScanViewModel>();
            """),
        new("5. 把值显示到页面", "把下面的 TextBlock 放进看板现有布局。使用编译绑定时，页面的 x:DataType 应指向持有 LastCode 的 ViewModel。导航框架会给路由页面设置 DataContext 并调用进入方法。手动设置 DataContext 的普通控件需要在加载和卸载时自行管理订阅，可以把上面的进入、离开逻辑提取为 Start 和 Stop 方法。", """
            <TextBlock Text="{Binding LastCode}" FontSize="22" />
            """, "XML"),
        new("6. 不接设备也能检查", "在采集模块中处理工具栏命令的服务构造函数中注入 Scanner scanner，保存到字段 _scanner。在命令方法中执行下面这一行。先打开看板，再从工具栏触发命令，稍后应显示“入口 · SN-001”。离开再进入三次，再触发一次，回调应只执行一次。若切换到采集页会关闭看板，请在看板仍显示时从后台服务或工具栏触发。", """
            _scanner.Accept("  SN-001  ");
            """),
        new("为什么看板打开后没有上一次扫码？", "注册单例只告诉容器怎样创建对象。没有人解析或打开页面，构造函数就还没执行。即使页面已经构造，在 OnNavigatedTo 前也还没有这个订阅。若看板要显示刚打开前的最后一次扫码，把两端都换成“缓冲消息与状态回放”中的接口。每次扫码都必须留存时，先写入业务存储，再通知页面刷新。"),
        new("共享原理：两个模块各有容器，为什么能互相收到？", "AddMessenger 在父容器登记 MessengerRoot 和开放泛型的消息核心。AddSharedService 汇总共享登记。创建模块时，SharedServiceCollection.AddToChild 把父容器的 MessengerRoot 实例交给模块，同时登记子容器自己的收发适配器。解析 ISubscriber<BarcodeScanned> 时，ChildBroker<BarcodeScanned> 通过 MessengerRoot.Get 取回父容器的 MessageBrokerCore<BarcodeScanned>。另一个模块解析发布端时，会找到同一份核心。"),
        new("怎样跟踪一条扫码消息？", "在 Scanner.Accept 的 Publish 前面、订阅的 lambda 入口、Dispatcher.UIThread.Post 内的赋值行各打一个断点。先打开看板再扫码。第一个断点检查条码是否为空，第二个确认消息确实到达，第三个检查界面调度。Publish 返回只代表同步订阅回调已经返回，排入 UI 队列的赋值可能还没有执行。"),
        new("复现实验：只释放发送模块，接收模块还能工作吗？", "下面是独立验证方法，放在测试类中。引入 Demo.Scan、MessagePipe、Microsoft.Extensions.DependencyInjection、Scaffold.Messenger 和 Scaffold.DependencyInjection.Shared。先用两个子容器模拟两个模块，再释放采集模块，最后由根容器发布。应得到 A01、A02。实际模块已经由框架建立，不要在业务页面重复构建。",
            """
            public static string VerifySharing() {
                using var root = new ServiceCollection().AddMessenger()
                    .AddSharedService(new SharedServiceCollection()).BuildServiceProvider();
                var shared = root.GetRequiredService<SharedServiceCollection>();
                using var panel = shared.AddToChild(new ServiceCollection(), root).BuildServiceProvider();
                var codes = new List<string>();
                using var listener = panel.GetRequiredService<ISubscriber<BarcodeScanned>>()
                    .Subscribe(message => codes.Add(message.Code));

                using (var device = shared.AddToChild(new ServiceCollection(), root).BuildServiceProvider()) {
                    device.GetRequiredService<IPublisher<BarcodeScanned>>()
                        .Publish(new BarcodeScanned("入口", "A01"));
                } // 采集模块结束，共享核心仍在父容器中。
                root.GetRequiredService<IPublisher<BarcodeScanned>>()
                    .Publish(new BarcodeScanned("入口", "A02"));
                return string.Join("、", codes);
            }
            """),
        new("易错点：每个模块自己 AddMessenger 一次", "独立 new ServiceCollection().AddMessenger().BuildServiceProvider() 会建立另外一套服务。发布和订阅都能解析成功，但两边没有共享核心。在框架子容器中重复登记还可能与 AddToChild 的同类型服务发生冲突。先核对 Program.cs 的注册顺序，再检查模块是否仍通过 BuildChildServiceProvider 创建。不要用两个发布对象是否引用相等来判断共享。"),
        new("易错点：旧页面的回调在新页面打开后才执行", "Dispose 只阻止后续订阅调用，已经排进 UI 队列的委托不会被撤回。只检查 _subscription != null，快速离开并重新打开时，旧任务可能看到了新句柄。可以给每次进入分配一个标记，回调先捕获标记，在 UI 线程写入前检查是否仍属这次进入。下面替换原类的进入和释放方法，保留原有 OnNavigatedFrom。",
            """
            private object? _visit;

            public void OnNavigatedTo(NavigationContext context) {
                if (_subscription != null) return;
                var visit = new object();
                _visit = visit;
                _subscription = subscriber.Subscribe(scan => {
                    Dispatcher.UIThread.Post(() => {
                        if (!ReferenceEquals(_visit, visit)) return;
                        LastCode = $"{scan.Station} · {scan.Code}";
                    });
                });
            }

            public void Dispose() {
                _visit = null;
                _subscription?.Dispose();
                _subscription = null;
            }
            """),
        new("应该在哪里清理？", "只在页面可见时工作，用 OnNavigatedTo 配对 OnNavigatedFrom。手动创建的控件用加载和卸载事件配对。随模块长期存在的服务实现 IDisposable，在 Dispose 里释放订阅。服务若由自己 new 出来，就由创建者调用 Dispose。把生命周期缩短到每次按钮点击，会漏收后续消息，拖到应用退出又容易造成后台页面重复处理。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
