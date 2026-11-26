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
[Description("SingletonModule 特性文档")]
[PageRouter<Control, DiDocsPage>(Target = "SingletonModuleDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsSingletonModuleViewModel))]
public partial class ScaffoldDocsSingletonModuleViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsSingletonModuleViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsSingletonModuleViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块注册";
    public string Title => "用 [SingletonModule] 声明模块入口";
    public string Summary => "[SingletonModule] 为模块生成静态 Instance，供宿主的模块定位器使用。它只决定模块入口如何创建，不会把模块内的服务自动变成全局单例。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("声明模块单例", "在模块项目中选择一个继承 ScaffoldModule 的非抽象 partial 类，并引用 Scaffold.DiProvider.Gen 作为 Analyzer。以下示例的入口是 InventoryModule.Instance。生成器直接调用无参构造函数，不通过 DI 解析模块构造参数。",
            """
            using Microsoft.Extensions.DependencyInjection;
            using Scaffold.Common.Package.Startup;
            using Scaffold.DiProvider.Attributes;
            using Scaffold.DiProvider.Gen;
            using Scaffold.Mvvm.Module;

            [SingletonModule]
            [ModuleName("Inventory")]
            public partial class InventoryModule : ScaffoldModule {
                public override void StartupCommand(StartupCommand? command = null) { }
                public override void RegisterTypes(IServiceCollection services) => services.AddInventoryModule();
                public override void OnInitialized(IServiceProvider provider) { }
                public override void OnShutdown() { }
            }
            """),
        new("在静态构造函数里登记全局公共服务", "以框架的 MvvmModule 为例：它先登记 NavigationRegistry，再让 INavigationService 的工厂返回同一个注册表。父容器负责提供实例，各模块子容器解析到的是父容器的同一对象。这里截取的是已有注册，不要在业务模块重复登记这两个类型。",
            """
            static MvvmModule() {
                SharedServiceCollection.Instance
                    .Register<NavigationRegistry>(_ => new NavigationRegistry())
                    .Register<INavigationService>(provider =>
                        provider.GetRequiredService<NavigationRegistry>());
            }
            """),
        new("静态构造只登记，不提前解析", "SharedServiceCollection 位于 Scaffold.DependencyInjection.Shared。把依赖父容器的创建逻辑放进 Register 的工厂，不要在静态构造函数中直接取服务。仅供本模块使用的服务仍应写在 RegisterTypes；即使在那里调用 AddSingleton，也不等于跨容器共享。"),
        new("宿主顺序不能颠倒", "模块静态构造函数在类型首次初始化时执行。当前宿主先通过 AddLocatorModules 访问模块的 Instance，再调用 AddSharedService 将登记项加入父容器并封存共享注册表。若等到 RegisterTypes 或 OnInitialized 才登记共享服务，就已经太晚。以下是现有启动链中的相关顺序：",
            """
            .AddProjectModule(ModuleCollection.AddLocatorModules)
            .AddUsingModule()
            .AddSharedService()
            .BuildServiceProviderAndOpenChild()
            .BuildUsingModules()
            .UseModule()
            """),
        new("生成失败时检查什么？", "同一程序集只能有一个 [SingletonModule]。模块类及其外层类型需要是 partial；不要手写同名 Instance 成员。如果自己声明了带参构造函数，也要提供一个无参构造函数，可以是 private。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
