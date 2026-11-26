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
[Description("RouterGen 特性文档")]
[PageRouter<Control, DiDocsPage>(Target = "RouterGenDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsRouterGenViewModel))]
public partial class ScaffoldDocsRouterGenViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsRouterGenViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsRouterGenViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块路由";
    public string Title => "用 [RouterGen] 生成路由常量";
    public string Summary => "在页面或 ViewModel 上用 [PageRouter] 声明一次 Target，导航时就能按名称引用它，不必再手写字符串。[RouterGen] 生成的是常量，不会替你注册或打开页面。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("在模块入口启用生成", "把 [RouterGen] 标在模块重写的 OnInitialized 上。第一个参数指定要识别的注册服务类型，第二个参数是生成类的前缀：ScaffoldDocs 会生成 ScaffoldDocsGenRoute。文档模块同时使用 [RouteRegister] 收集 [PageRouter] 声明，再调用生成的扩展方法完成注册。",
            """
            [RouterGen(typeof(INavigationService), "ScaffoldDocs")]
            [RouteRegister(RegisterType = typeof(INavigationService), RegisterMethod = "RegisterDocsModuleRoutes")]
            public override void OnInitialized(IServiceProvider containerProvider) {
                containerProvider.GetRequiredService<INavigationService>().RegisterDocsModuleRoutes();
            }
            """),
        new("用常量打开本文档", "本文档的 Target 是 RouterGenDocs，因此模块命名空间下会生成 ScaffoldDocsGenRoute.RouterGenDocs，值仍是字符串 RouterGenDocs。即使多个文档共用 DiDocsPage，也应按各自的 Target 导航，而不是按共享页面的类名导航。示例中的 regionName 是已注册的区域名。",
            """
            regionManager.RequestNavigate(regionName, ScaffoldDocsGenRoute.RouterGenDocs, result => { });
            """),
        new("手写注册也能生成常量", "如果不使用 [PageRouter]，也可以在同一个 OnInitialized 中直接调用导航服务的 Register。例如，假设模块容器已用 SettingsPage 作为键注册了设置页，下面的代码会注册路由并生成 SettingsGenRoute.Settings。生成器不会进入其他辅助方法查找 Register。",
            """
            [RouterGen(typeof(INavigationService), "Settings")]
            public override void OnInitialized(IServiceProvider containerProvider) {
                var navigation = containerProvider.GetRequiredService<INavigationService>();
                navigation.Register<Control, SettingsPage>("Settings", SettingsModuleCfg.Module, nameof(SettingsPage));
            }
            """),
        new("常量没有生成时", "先检查模块项目是否已将 Scaffold.DiProvider.Gen 作为 Analyzer 引用。SDI017 表示特性位置不对；SDI018 提示检查服务类型和生成类名；SDI019 提示检查路由值。路由值会直接作为字段名，所以可以用 SettingsHome，但不能用 settings/home。手写 Register 的第一个参数必须是编译期常量，例如字符串字面量或 nameof 表达式。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
