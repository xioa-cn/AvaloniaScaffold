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
[Description("PageRouter 特性文档")]
[PageRouter<Control, DiDocsPage>(Target = "PageRouterDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsPageRouterViewModel))]
public partial class ScaffoldDocsPageRouterViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsPageRouterViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsPageRouterViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块路由";
    public string Title => "用 [PageRouter] 声明页面或 ViewModel 路由";
    public string Summary => "导航目标固定为一个页面时，可以把特性写在页面上。如果多个目标共用同一种页面，却需要不同的数据和行为，就把特性分别写在 ViewModel 上，让每个 ViewModel 指定自己的页面。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("写在页面上：按页面导航", "两个泛型参数分别是页面在 DI 中注册的服务类型和实际页面类型；第二个参数始终是页面，不是 ViewModel。假设 SettingsPage 已按 Control 和相应服务键注册，可在页面类上这样声明。导航时先解析页面；若页面实现 IScaffoldDataContext，再由页面设置 DataContext。",
            """
            [PageRouter<Control, SettingsPage>(Target = "SettingsHome", ContainerName = SettingsModuleCfg.Module,
                ServiceKey = nameof(SettingsPage))]
            public partial class SettingsPage : UserControl { }
            """),
        new("写在 ViewModel 上：同一页面显示不同文档", "下面是两篇文档各自的特性声明。两者使用同一个 DiDocsPage 页面类型、容器和页面服务键，但 Target 不同，ViewModelKey 也分别匹配各自的 DI 注册。共用页面类型时将页面注册为 Transient，让不同路由可以持有各自的页面实例。",
            """
            // 标在 ScaffoldDocsPageRouterViewModel 上
            [PageRouter<Control, DiDocsPage>(Target = "PageRouterDocs", ContainerName = DocsModuleCfg.Module,
                ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsPageRouterViewModel))]

            // 标在 ScaffoldDocsRouteRegisterViewModel 上
            [PageRouter<Control, DiDocsPage>(Target = "RouteRegisterDocs", ContainerName = DocsModuleCfg.Module,
                ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsRouteRegisterViewModel))]
            """),
        new("谁来设置 DataContext？", "对于实现 INavigationAware 的 partial ViewModel，生成器会补上 IPageViewModel<TPage> 的实现。导航按目标解析对应的 ViewModel 和页面，通过 IPageViewModel.Initialize() 初始化；默认实现把页面的 DataContext 设为这个 ViewModel，不再调用页面的 IScaffoldDataContext.SetDataContext。"),
        new("按 Target 导航，而不是按服务键导航", "Target 是唯一的路由名，不能包含 ? 或 #。ContainerName 选择 DI 容器，不填时使用父容器；ServiceKey 和 ViewModelKey 分别用于解析页面和 ViewModel，不填则按无键服务解析。特性不会替你注册 DI 服务。模块初始化时须调用 [RouteRegister] 生成的方法；若同时启用 [RouterGen]，可直接用生成的常量打开本文档。",
            """
            regionManager.RequestNavigate(regionName, ScaffoldDocsGenRoute.PageRouterDocs, result => { });
            """)
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
