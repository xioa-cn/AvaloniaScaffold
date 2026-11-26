using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service]
[PropertiesSource]
[Description("Service Attribute Docs")]
[PageRouter<Control, DiDocsPage>(Target = nameof(DiDocsPage), ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DiDocsDiServiceViewModel))]
public partial class DiDocsDiServiceViewModel : ViewModelBase, IAutomaticGeneration, INavigationAware, IDocsArticle {
    public string PageTitle => "依赖注入文档";
    public string Breadcrumb => "开发文档  /  容器注册";
    public string Title => "用 [Service] 注册服务";
    public string Summary => "把普通类或 ViewModel 交给依赖注入容器创建。用 [Service] 标记类，用 [ScaffoldConstructor] 指定容器应调用的构造函数。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("声明服务", "下面将 DocumentCatalog 注册为 IDocumentCatalog。构造函数需要的依赖也必须先注册到容器。",
            """
            using Microsoft.Extensions.DependencyInjection;
            using Scaffold.DiProvider.Attributes;
            using Scaffold.DiProvider.Gen;

            public interface IDocumentCatalog { }

            [Service]
            public class DocumentCatalog : IDocumentCatalog {
                [ScaffoldConstructor(ServiceType = typeof(IDocumentCatalog),
                    ServiceLifetime = ServiceLifetime.Singleton)]
                public DocumentCatalog() { }
            }
            """),
        new("注册并使用", "在模块的 RegisterTypes 中调用生成的注册扩展。注册后，在使用方的构造函数中接收 IDocumentCatalog，或从同一个容器解析它。",
            """
            // DocsModule.RegisterTypes
            servicesCollection.AddDocsModule();

            // 从已构建的模块容器获取服务
            var catalog = provider.GetRequiredService<IDocumentCatalog>();
            """),
        new("选择生命周期", "省略 ServiceType 时按具体类注册。省略 ServiceLifetime 时为 Transient，每次解析创建新实例；Scoped 在同一作用域内复用；Singleton 在该容器内复用。"),
        new("按键区分同类服务", "同一个服务类型有多个实现时，可在构造函数特性上设置 ServiceKeyed。解析时使用相同的服务类型和键，不能用无键解析代替。",
            """
            [ScaffoldConstructor(ServiceType = typeof(IDocumentCatalog), ServiceKeyed = "local")]
            public DocumentCatalog() { }

            // 从模块容器解析
            var catalog = provider.GetRequiredKeyedService<IDocumentCatalog>("local");
            """),
        new("遇到生成错误时", "SDI029：检查类上的标记。直接或间接继承 Control 的页面用 [Component]，普通类用 [Service]，不要同时标注。SDI030：当前类缺少标记了 [ScaffoldConstructor] 的构造函数。SDI002：有多个构造函数被标记，只保留一个。")
    ];

    [InjectionConstructor]
    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsDiServiceViewModel), ServiceType = typeof(DiDocsDiServiceViewModel),
        ServiceLifetime = ServiceLifetime.Singleton)]
    public partial DiDocsDiServiceViewModel();

    public void ConstructionInitialization() {
    }

    public bool IsNavigationTarget(NavigationContext navigationContext) {
        return true;
    }

    public void OnNavigatedFrom(NavigationContext navigationContext) {
    }

    public void OnNavigatedTo(NavigationContext navigationContext) {
    }
}