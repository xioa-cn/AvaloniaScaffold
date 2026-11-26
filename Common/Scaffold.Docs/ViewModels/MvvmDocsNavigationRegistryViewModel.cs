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
[Description("INavigationService 与 NavigationRegistry：手动注册导航目标")]
[PageRouter<Control, DiDocsPage>(Target = "NavigationRegistryDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsNavigationRegistryViewModel))]
public partial class MvvmDocsNavigationRegistryViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsNavigationRegistryViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsNavigationRegistryViewModel() { }

    public string PageTitle => "区域导航文档";
    public string Breadcrumb => "开发文档  /  路由注册表";
    public string Title => "INavigationService 与 NavigationRegistry：注册目标不等于打开页面";
    public string Summary => "注册回答“看到这个 Target，要怎样取得页面？”，请求导航才回答“现在在哪个区域打开它？”。INavigationService 只有注册和添加访问规则的方法，没有 RequestNavigate。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("先取得宿主正在使用的注册表", "MvvmModule 将 INavigationService 映射到同一个 NavigationRegistry。模块初始化时从已有服务容器解析接口即可；自己 new 一个注册表不会给宿主添加路由。下面用 Docs 模块已有的页面和 VM 服务演示，ManualDocs.* 是示例新增的 Target，不是现有菜单项。注册代码各执行一次，不要与生成的注册方法重复登记同一个 Target。",
            """
            var routes = provider.GetRequiredService<INavigationService>();
            var module = DocsModuleCfg.Module;
            var pageKey = nameof(DiDocsPage);
            """),
        new("按类型注册：两个 Register 重载", "已知类型时用泛型：TService 是容器登记的服务类型，TImplementation 是必须能赋给它的具体页面。运行时才知道类型时用 Type 重载；serviceType 省略则按 viewType 解析。containerName 和 serviceKey 均可省略：分别表示父容器和无键服务。指定未知容器不会回退。两种重载都不会向 DI 注册页面，也不会反射构造页面；需要新实例时才解析服务并校验返回类型。下面只演示页面解析，不为共享文档页指定文章 VM。",
            """
            routes.Register<Control, DiDocsPage>("ManualDocs.Page", module, pageKey);

            routes.Register("ManualDocs.Runtime", viewType: typeof(DiDocsPage),
                containerName: module, serviceKey: pageKey, serviceType: typeof(Control));
            """),
        new("按工厂注册：需要实例时才执行", "工厂重载接收 target、Func<IServiceProvider, object> factory、可选 containerName 和可选 viewType。传给工厂的是目标容器，不是发起导航的 VM 的容器。工厂可自行构造页面，也可像下面这样解析已有服务，不能返回 null。viewType 是查找可复用页面的提示，不是 DI 服务类型；不填时仍可复用先前由同一注册记录解析的页面。普通类型和工厂路由在创建路径上都会检查 IScaffoldDataContext，若页面实现它就调用 SetDataContext(provider)。",
            """
            routes.Register("ManualDocs.Factory",
                factory: services => services.GetRequiredKeyedService<Control>(pageKey),
                containerName: module, viewType: typeof(DiDocsPage));
            """),
        new("按 VM 注册：为共享页面选择文章", "RegisterViewModel<TService, TPage, TViewModel> 要求 TPage 是实现 TService 的 Control，TViewModel 实现 IPageViewModel<TPage>。两个键互不替代：viewModelKey 用来先取 VM；serviceKey 只在需要从同一容器解析页面时使用。未实现 INavigationPageBinding 的 VM 可直接提供 BindingPage；实现绑定接口的 VM 则由框架解析页面并调用 BindPage。初始化前会检查 BindingPage 是否就是选中的页面，再调用 VM.Initialize()；默认实现把 VM 设为页面的 DataContext，不走页面的 SetDataContext。",
            """
            routes.RegisterViewModel<Control, DiDocsPage, MvvmDocsRegionViewsViewModel>(
                "ManualDocs.Views", containerName: module, serviceKey: pageKey,
                viewModelKey: nameof(MvvmDocsRegionViewsViewModel));
            routes.RegisterViewModel<Control, DiDocsPage, MvvmDocsRegionNavigationServiceViewModel>(
                "ManualDocs.Events", containerName: module, serviceKey: pageKey,
                viewModelKey: nameof(MvvmDocsRegionNavigationServiceViewModel));
            """),
        new("请求导航：区域名和 Target 分开传", "在 UI 线程调用下面的代码。regionName 是宿主已挂载的区域名，ManualDocs.Views 是上一步登记的 Target。注册表匹配时去掉查询和片段，参数仍在导航上下文中。IRegionManager.RequestNavigate 的返回值只说明是否找到区域，最终是否进入页面要看回调。若已有 IRegion，也可以直接调用它的 NavigationService.RequestNavigate，不必重复指定区域名。",
            """
            bool foundRegion = regions.RequestNavigate(regionName, "ManualDocs.Views?tab=api", result => {
                if (result.Error is { } error) Console.WriteLine(error.Message);
                else if (result.Result == true) Console.WriteLine($"已打开 {result.Context.Uri}");
                else Console.WriteLine("已取消导航");
            });
            """),
        new("AddAccessRule：注册访问规则，不是删除路由", "AddAccessRule(Func<string, bool> rule) 将规则追加到共享注册表。规则拿到的是去掉查询和片段的 Target，不是区域名或容器名。没有规则时允许访问；有多条规则时必须全部通过。区域导航服务在离开确认通过之后、解析目标之前检查规则；拒绝会得到带 UnauthorizedAccessException 的失败结果，不是用户取消。示例只限制 Events，其余路由原样放行。",
            """
            routes.AddAccessRule(target => target != "ManualDocs.Events" || canReadEvents());
            """),
        new("MatchesRegistration：核对路由登记，不测试页面能否打开", "此方法只在具体类 NavigationRegistry 上公开，签名是 bool MatchesRegistration(string target, string containerName, string? serviceKey)。它直接用完整 target 字符串查表，并比较容器名和页面服务键，不去掉查询参数，也不比较 VM 键、运行工厂、检查权限或验证 DI。工厂重载的注册记录不保存 serviceKey，即便工厂内部按键解析了服务。",
            """
            var registry = provider.GetRequiredService<NavigationRegistry>();
            bool matches = registry.MatchesRegistration("ManualDocs.Views", module, pageKey);
            """),
        new("出错时，先分清是哪一步", "注册阶段：Target 不能为 null、空白或含 ?、#；名称按 Ordinal 区分大小写，同一个注册表内不可重复，即便模块不同。非 null 的容器名不能是空白；Type 重载会检查页面能否赋给服务类型。导航阶段：未知 Target 不回退到同名类型；容器未构建、DI 键不对、解析类型不符、工厂返回 null 或 VM 未绑定选定页面，都不能靠重复注册修好，应检查失败回调的 Error。"),
        new("源码对照", "接口签名见 Common/Scaffold.Mvvm/Navigation/INavigationService.cs。目标校验、四种注册路径和 MatchesRegistration 见 Navigation/Services/NavigationRegistry.cs；权限检查、页面复用和请求执行顺序见同目录下的 RegionNavigationService.cs。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
