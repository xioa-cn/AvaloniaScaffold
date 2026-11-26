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
[Description("RouteRegister 特性文档")]
[PageRouter<Control, DiDocsPage>(Target = "RouteRegisterDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsRouteRegisterViewModel))]
public partial class ScaffoldDocsRouteRegisterViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsRouteRegisterViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsRouteRegisterViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块路由";
    public string Title => "用 [RouteRegister] 批量注册模块路由";
    public string Summary => "[PageRouter] 声明可导航的目标，[RouteRegister] 把当前项目中的声明汇总成一个扩展方法。编译只会生成方法；模块初始化时调用它，目标才会进入导航服务的路由表。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("使用默认注册方法", "将 [RouteRegister] 标在模块重写的 ScaffoldModule.OnInitialized 上。默认接收类型是 INavigationService，方法名是 NavigateRegister。模块项目需要引用 Scaffold.DiProvider.Gen 作为 Analyzer。",
            """
            [RouteRegister]
            public override void OnInitialized(IServiceProvider containerProvider) {
                containerProvider.GetRequiredService<INavigationService>().NavigateRegister();
            }
            """),
        new("为模块指定方法名", "文档模块使用 RegisterMethod 将方法命名为 RegisterDocsModuleRoutes；RegisterType 指定在哪种服务上调用这个扩展方法。这里显式写出的 INavigationService 就是默认值。[RouterGen] 可以一起使用，它生成路由名常量，不负责执行注册。",
            """
            [RouterGen(typeof(INavigationService), "ScaffoldDocs")]
            [RouteRegister(RegisterType = typeof(INavigationService), RegisterMethod = "RegisterDocsModuleRoutes")]
            public override void OnInitialized(IServiceProvider containerProvider) {
                containerProvider.GetRequiredService<INavigationService>().RegisterDocsModuleRoutes();
            }
            """),
        new("共用页面时注册的是哪一个目标？", "[PageRouter] 标记在页面上时，生成的方法调用 Register；标记在实现 INavigationAware 的 ViewModel 上时，则调用 RegisterViewModel。下面是本文档对应的注册项，不需要手写。Target 区分文档，页面键和 ViewModel 键分别用于从模块容器解析对应实例。",
            """
            navigationService.RegisterViewModel<Control, DiDocsPage, ScaffoldDocsRouteRegisterViewModel>(
                "RouteRegisterDocs", DocsModuleCfg.Module,
                nameof(DiDocsPage), nameof(ScaffoldDocsRouteRegisterViewModel));
            """),
        new("路由找不到时如何排查", "先检查模块初始化时是否调用了生成的方法，再核对导航使用的 Target。若已经找到路由却无法解析页面或 ViewModel，应检查 ContainerName 和两个服务键是否匹配 DI 注册；[RouteRegister] 不会替你注册 DI 服务。若编译报告 SDI031，先按诊断检查特性位置、方法命名冲突或重复的 Target。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
