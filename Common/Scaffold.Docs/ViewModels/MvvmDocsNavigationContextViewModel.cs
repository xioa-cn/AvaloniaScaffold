using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service]
[Description("NavigationContext：一次区域导航的上下文")]
[PageRouter<Control, DiDocsPage>(Target = "NavigationContextDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsNavigationContextViewModel))]
public partial class MvvmDocsNavigationContextViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsNavigationContextViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsNavigationContextViewModel() { }

    public string PageTitle => "区域导航文档";
    public string Breadcrumb => "开发文档  /  导航上下文";
    public string Title => "NavigationContext：跟踪一次区域导航";
    public string Summary => "从订单列表打开详情时，离开确认、旧实例的复用判断、详情页的进入回调和最终结果都需要知道同一件事：这次请求要去哪里？NavigationContext 把执行请求的区域导航服务、原始 URI 和合并后的参数放在一起。它描述的是请求，不是页面的 DataContext，也不是导航是否成功的标志。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("从列表发出一次请求", "现有宿主在 MainPageViewModel 中向 MainContent 区域导航，目标取自 item.Target。为演示参数，下面使用假设的 OrdersContent 区域和 OrderDetails 路由，它们不是项目自带入口。tab=items 是示例详情页自行解释的参数，并不会让框架自动切换标签；orderId 则作为整数对象参数传入。",
            """
            var extra = new NavigationParameters { { "orderId", 1042 } };
            var result = await regions.RequestNavigateAsync(
                "OrdersContent", "OrderDetails?tab=items#summary", extra);
            """),
        new("三个属性分别回答什么？", "NavigationService 是执行本次请求的 IRegionNavigationService，可用它访问该区域的 Journal；它不是全局 IRegionManager，也不是服务容器。Uri 是原始目标，保留查询串和片段；它不包含区域名或额外传入的对象参数。Parameters 才是业务代码要读取的完整参数集合。三个属性均只读，但 Parameters 所指的集合本身可修改。",
            """
            var context = result.Context;
            var target = context.Uri.OriginalString;                 // OrderDetails?tab=items#summary
            var tab = context.Parameters.GetValue<string>("tab");    // items
            var id = context.Parameters.GetValue<int>("orderId");    // 1042
            var journal = context.NavigationService.Journal;         // 本区域的历史
            """),
        new("两个公共构造函数：只建上下文，不执行导航", "业务页面通常在回调里接收上下文。需要单独验证 VM 时，可以传入有效的区域导航服务和 Uri 手动构造。两个参数的重载只解析查询串；三个参数的重载再追加 NavigationParameters，传 null 等同于不追加。service 和 uri 均不能为 null。构造对象本身不会创建页面、触发生命周期或记录历史。",
            """
            var service = regions.Regions["OrdersContent"].NavigationService;
            var uri = new Uri("OrderDetails?tab=items#summary", UriKind.Relative);
            var queryOnly = new NavigationContext(service, uri);
            var withOrder = new NavigationContext(service, uri,
                new NavigationParameters { { "orderId", 1042 } });
            """),
        new("同名键不会覆盖，片段不会变成参数", "构造时先排除 # 后的片段，再解析 ? 后的查询串，最后按原顺序追加对象参数。若 URI 和对象都提供 orderId，单值读取拿到的是第一个，不会用后者覆盖。需要多个值时使用 GetValues<T>；如果业务只允许一个订单号，就只在一个地方传它。",
            """
            var args = new NavigationParameters { { "orderId", 2048 } };
            var context = new NavigationContext(service,
                new Uri("OrderDetails?orderId=1042#summary", UriKind.Relative), args);
            var first = context.Parameters.GetValue<int>("orderId");             // 1042
            var all = context.Parameters.GetValues<int>("orderId").ToArray();    // [1042, 2048]
            """),
        new("同一上下文，四个读取时机", "离开确认收到它，是为了决定是否允许前往这个目的地；IsNavigationTarget 收到它，是为了判断现有详情 VM 能否展示请求中的订单；OnNavigatedFrom 读到的仍是即将前往的目的地，不是正在离开的旧订单；OnNavigatedTo 在目标激活后，用它刷新本次订单。需要保存旧订单草稿时，请使用旧 VM 已保存的 OrderId，不要用即将前往的订单号。"),
        new("详情接收：只保留需要的业务值", "参数是输入，不是验证结果。用 TryGetValue 检查缺失或转换失败，再检查 ID 是否为正数。一般只需在 VM 中保留已验证的订单号和标签，不必缓存整个上下文，也不要在离开回调里改写 Parameters 作为隐蔽的传值渠道：后续回调消费的是同一请求。",
            """
            public void OnNavigatedTo(NavigationContext context) {
                if (!context.Parameters.TryGetValue<int>("orderId", out var id) || id <= 0)
                    throw new ArgumentException("订单详情需要正整数 orderId。");

                OrderId = id;
                SelectedTab = context.Parameters.GetValue<string>("tab") ?? "summary";
            }
            """),
        new("请求结束：用 Context 定位，用 Result 判断", "即使原页面拒绝离开，结果中也有请求上下文；有 Context 不代表目标已激活。排查时从 result.Context.Uri 确认请求目标，从 Parameters 检查订单号，再看 Result 和 Error。成功时 Result 为 true；拒绝离开时为 false 且没有异常；找不到路由等错误则应查看 Error。"),
        new("回访：历史保存参数快照，不保存对象副本", "成功的普通导航会把上下文快照写入本区域的 Journal。后退或前进时，框架沿正常导航流程重新发出请求，但直接使用已合并的参数，不会再追加一份 URI 查询参数，也不会新增历史项。CurrentEntry 返回副本；向副本的 Parameters 追加条目或通过索引器替换值，不会改写历史集合。若参数值是可变对象，只复制其引用，不会冻结其内容。希望回访时读取订单最新状态，传订单 ID，而不是把整份可变订单当作历史快照。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
