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
[Description("Component Attribute Docs")]
[PageRouter<Control, DiDocsPage>(Target = "ComponentDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DiDocsDiComponentViewModel))]
public partial class DiDocsDiComponentViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsDiComponentViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DiDocsDiComponentViewModel() { }

    public string PageTitle => "依赖注入文档";
    public string Breadcrumb => "开发文档  /  容器注册";
    public string Title => "用 [Component] 注册控件";
    public string Summary => "当容器需要创建一个 Avalonia 控件时，在类上标记 [Component]，在要调用的构造函数上标记 [ScaffoldConstructor]。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("哪些类用 [Component]？", "看基类，不看文件名。UserControl、Window，以及通过自定义基类间接继承 Control 的类型，都用 [Component] 参与构造函数注册。本文复用的 DiDocsPage 是控件；提供文章内容的 ViewModel 不是控件，因此用 [Service]。"),
        new("声明页面组件", "下面把文档页按 Control 类型、以 DiDocsPage 为键注册。Transient 表示每次从容器解析时创建新页面，让多个文档路由可以使用同一种页面而不共用控件实例。",
            """
            using Avalonia.Controls;
            using Microsoft.Extensions.DependencyInjection;
            using Scaffold.DiProvider.Attributes;
            using Scaffold.DiProvider.Gen;

            [Component]
            public partial class DiDocsPage : UserControl {
                [ScaffoldConstructor(ServiceType = typeof(Control),
                    ServiceKeyed = nameof(DiDocsPage),
                    ServiceLifetime = ServiceLifetime.Transient)]
                public DiDocsPage() => InitializeComponent();
            }
            """),
        new("注册与解析", "在 DocsModule.RegisterTypes 中调用生成的模块注册扩展。直接取页面时，用注册时的服务类型和键；本例注册的是带键的 Control，不是无键的 DiDocsPage。",
            """
            servicesCollection.AddDocsModule();

            // 从已构建的文档模块容器解析页面
            var page = provider.GetRequiredKeyedService<Control>(nameof(DiDocsPage));
            """),
        new("同一页面展示不同文档", "[Component] 负责创建控件，不会自动创建导航入口。把 [PageRouter] 写在各自的 VM 上：每篇文章使用独立的 Target 和 ViewModelKey，页面的 ServiceKey 则保持一致。下面是本文的路由声明。",
            """
            [PageRouter<Control, DiDocsPage>(Target = "ComponentDocs",
                ContainerName = DocsModuleCfg.Module,
                ServiceKey = nameof(DiDocsPage),
                ViewModelKey = nameof(DiDocsDiComponentViewModel))]
            """),
        new("排查构造函数标记", "SDI029：检查控件自身是否只标记了 [Component]，基类的标记不能代替它。SDI030：给该控件的一个构造函数加上 [ScaffoldConstructor]。SDI002：若多个构造函数都被标记，只保留容器应调用的那一个。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}