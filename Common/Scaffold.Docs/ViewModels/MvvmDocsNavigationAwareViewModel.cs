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
[Description("INavigationAware：进入、离开与回访")]
[PageRouter<Control, DiDocsPage>(Target = "NavigationAwareDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsNavigationAwareViewModel))]
public partial class MvvmDocsNavigationAwareViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsNavigationAwareViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsNavigationAwareViewModel() { }

    public string PageTitle => "区域导航文档";
    public string Breadcrumb => "开发文档  /  区域导航";
    public string Title => "INavigationAware：进入、离开与回访";
    public string Summary => "打开订单 1042，返回列表，再次打开 1042：详情 VM 可能还是原来的实例，但订单状态可能已经改变。构造函数负责准备实例，IsNavigationTarget 判断旧实例是否适用，OnNavigatedTo 才负责本次进入的刷新。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("先看一次导航的顺序", "离开确认通过且目标允许访问后，导航服务先在区域内寻找可以复用的目标；没有匹配项才从容器解析。确定目标后，先通知原活动页 OnNavigatedFrom，再激活目标并调用 OnNavigatedTo。第一次打开且没有候选时，不会先在新实例上调用 IsNavigationTarget。"),
        new("用订单详情实现三个方法", "示例中的 IOrderSummaryCache 是业务层提供的内存缓存，ReadStatus 按订单 ID 读取当前状态。构造函数只保存缓存依赖；即使详情页被复用，进入时仍会重读状态。离开时暂停只应在详情活动期间启用的操作，不清掉用于判断回访的 OrderId。",
            """
            public partial class OrderDetailsViewModel : ViewModelBase, INavigationAware {
                private readonly IOrderSummaryCache _cache;
                public int OrderId { get; private set; }

                [ObservableProperty] public partial string Status { get; set; } = "";
                [ObservableProperty] public partial bool IsActive { get; set; }

                public OrderDetailsViewModel(IOrderSummaryCache cache) => _cache = cache;

                public bool IsNavigationTarget(NavigationContext context) =>
                    context.Parameters.TryGetValue<int>("orderId", out var id) && id > 0 && id == OrderId;

                public void OnNavigatedTo(NavigationContext context) {
                    if (!context.Parameters.TryGetValue<int>("orderId", out var id) || id <= 0)
                        throw new ArgumentException("详情页需要有效的 orderId。");
                    OrderId = id;
                    Status = _cache.ReadStatus(id);
                    IsActive = true;
                }

                public void OnNavigatedFrom(NavigationContext context) => IsActive = false;
            }
            """),
        new("IsNavigationTarget：只回答能不能复用", "区域中保留了订单 1042 的页面时，再次请求同一路由和订单 1042，该实例返回 true；请求 2048 则返回 false，导航服务继续寻找其他候选，没有才创建。false 不是拒绝导航。判断可能在多个候选上执行，不要在这里加载数据、修改订单号或订阅事件。若不同订单必须保留各自状态，应让页面及其有状态的 VM 都能创建独立实例。"),
        new("OnNavigatedFrom：离开不等于销毁", "它收到的是本次要去的目标上下文，不是上一次进入本页的参数。要保存当前订单草稿，请用 VM 已保存的 OrderId，而不是从离开参数猜测。适合在这里暂停计时器、取消当前页的加载或解除活动期间的订阅；需要询问用户是否放弃编辑，应使用 IConfirmNavigationRequest。在离开确认阶段取消时，不会执行本次切换的 From / To。"),
        new("OnNavigatedTo：第一次和回访都刷新", "第一次进入 1042 时读取参数和状态；返回列表后，若后台把订单改为“已发货”，回访 1042 时构造函数不一定重跑，OnNavigatedTo 会在激活后重读状态。每次进入都要做的刷新、恢复订阅放这里，依赖保存和固定命令创建放构造函数。构造阶段的 ConstructionInitialization 也不是导航回调。"),
        new("回调写在页面还是 VM？", "VM 主导的路由只通知页面当前的 DataContext，也就是详情 VM；普通页面路由则会检查页面及其 DataContext 是否实现接口。不必在两处重复刷新。像本文这样的静态文档没有随导航变化的数据，可以允许复用并保留空的进入、离开方法。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
