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
[Description("ScaffoldModule 基类文档")]
[PageRouter<Control, DiDocsPage>(Target = "ScaffoldModuleDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsScaffoldModuleViewModel))]
public partial class ScaffoldDocsScaffoldModuleViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsScaffoldModuleViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsScaffoldModuleViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块生命周期";
    public string Title => "ScaffoldModule：模块在什么时候做什么？";
    public string Summary => "ScaffoldModule 是模块入口的抽象基类。它把声明服务和使用服务分成两个阶段：在 RegisterTypes 中登记依赖，等模块容器建好后，再在 OnInitialized 中解析它们。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("宿主按阶段启动模块", "UseModule 并不是把一个模块全部初始化后才处理下一个。它先向所有已配置的模块传递启动参数，再分别调用 RegisterTypes，然后构建所有子容器，最后才逐个调用 OnInitialized。因此，进入 OnInitialized 时容器已经建好，但其他模块的初始化逻辑不一定已经执行。"),
        new("最小示例：注册服务，再使用它", "下面的模块先登记 InventoryIndex，等自己的子容器可用后才调用 Load。示例采用手动 DI 注册；如果服务已使用 [Service] 和 [ScaffoldConstructor]，则在 RegisterTypes 中调用生成的 AddInventoryModule()，无需再为同一个服务手动注册。",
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

                public override void RegisterTypes(IServiceCollection services) =>
                    services.AddSingleton<InventoryIndex>();

                public override void OnInitialized(IServiceProvider provider) =>
                    provider.GetRequiredService<InventoryIndex>().Load();

                public override void OnShutdown() { }
            }

            public sealed class InventoryIndex {
                public void Load() { }
            }
            """),
        new("StartupCommand：读取可选参数", "宿主从主容器获取 StartupCommand 并传入；没有注册时参数为 null。可在这里保存会影响后续注册的启动选项。不需要启动参数的模块保留空实现即可。"),
        new("RegisterTypes 与 OnInitialized：不要提前构建容器", "RegisterTypes 收到的是当前模块的 IServiceCollection，只在这里添加注册，不要自行调用 BuildServiceProvider。OnInitialized 收到的才是宿主构建好的模块 IServiceProvider。比如文档模块在此启用语言资源、获取 INavigationService 并注册页面路由。"),
        new("OnShutdown：约定退出清理", "模块可以在这里取消自己订阅的事件或停止后台工作。它是必须重写的抽象方法，但当前 UseModule 只负责启动，不调用 OnShutdown；如果清理工作依赖它，需要由宿主在退出流程中显式调用。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}