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
[Description("模块子容器与跨模块取服务")]
[PageRouter<Control, DiDocsPage>(Target = "ModuleContainerDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsModuleContainerViewModel))]
public partial class ScaffoldDocsModuleContainerViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsModuleContainerViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsModuleContainerViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块容器";
    public string Title => "模块子容器与跨模块取服务";
    public string Summary => "先判断谁拥有这份状态。服务只属于某个模块，就注册在它的子容器；其他模块偶尔需要它时，用 [FromContainer] 指向所有者。若父容器和各模块都必须看到同一份状态，就用 SharedServiceCollection 登记一次。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("父容器不是子容器的后备仓库", "宿主启动时注册的配置、启动参数和模块定位表等服务属于父容器。每个命名子容器从独立的 ServiceCollection 构建，不会在本地解析失败时自动回退到父容器，也不会搜索兄弟容器。模块在 RegisterTypes 中注册的页面、ViewModel 和业务服务默认只在自己的容器中可解析。"),
        new("场景一：库存模块拥有查询服务", "假设库存模块的容器名为 Inventory，IStockReader 是库存和报表模块都能引用的契约。下面的注册写在库存模块里。AddSingleton 表示在这个容器中复用；如果在报表模块再注册一次 StockReader，得到的是另一份实例。",
            """
            public override void RegisterTypes(IServiceCollection services) {
                services.AddSingleton<IStockReader, StockReader>();
            }
            """),
        new("报表模块显式向 Inventory 取服务", "在使用注入生成器的项目中，将 [Inject] 和 [FromContainer] 标在 readonly 字段上。这里填的是 module.config 的 Container.Name，不是 Module.Name。生成的构造函数从指定容器解析，并不把 IStockReader 注册到报表容器；实例的生命周期仍由库存模块决定。",
            """
            using Scaffold.DependencyInjection.Attributes;

            public partial class StockReport {
                [Inject, FromContainer("Inventory")]
                private readonly IStockReader _reader;

                [InjectionConstructor]
                public partial StockReport();
            }
            """),
        new("区分容器名与服务键", "[FromContainer] 不填名称时指向父容器；若服务是带键注册的，还要用 [InjectKey] 指定容器内部的服务键。目标子容器必须已经构建。容器存在但服务类型或键不匹配时，生成的 GetService / GetKeyedService 可能返回 null；不会改到另一个容器查找。"),
        new("场景二：所有模块共用一张导航表", "如果各模块各建一张表，A 注册的路由，B 就看不到。框架在 MvvmModule 的静态构造函数中登记 NavigationRegistry，再让 INavigationService 返回同一对象。下面摘自现有注册，不要在业务模块重复登记。共享工厂收到的是父容器，因此不能依赖只在某个子容器注册的服务。",
            """
            SharedServiceCollection.Instance
                .Register<NavigationRegistry>(_ => new NavigationRegistry())
                .Register<INavigationService>(parent =>
                    parent.GetRequiredService<NavigationRegistry>());
            """),
        new("共享之后，从自己的容器解析即可", "共享项要在宿主调用 AddSharedService() 之前登记；此调用会封存注册表，等到模块 RegisterTypes 才登记已经太晚。构建子容器时，框架把父容器解析出的同一实例加入每个子容器，所以模块无需知道其他容器的名字，也不用再次注册。RegisterChild 则是分发注册描述，让各子容器自行创建服务，不保证同一实例。",
            """
            public override void OnInitialized(IServiceProvider containerProvider) {
                var navigation = containerProvider.GetRequiredService<INavigationService>();
            }
            """)
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
