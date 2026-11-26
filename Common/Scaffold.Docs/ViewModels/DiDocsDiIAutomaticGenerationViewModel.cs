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
[Description("IAutomaticGeneration Docs")]
[PageRouter<Control, DiDocsPage>(Target = "IAutomaticGenerationDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DiDocsDiIAutomaticGenerationViewModel))]
public partial class DiDocsDiIAutomaticGenerationViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsDiIAutomaticGenerationViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DiDocsDiIAutomaticGenerationViewModel() { }

    public string PageTitle => "依赖注入文档";
    public string Breadcrumb => "开发文档  /  构造初始化";
    public string Title => "用 IAutomaticGeneration 在注入后初始化";
    public string Summary => "当初始状态依赖注入的字段或构造参数时，实现 ConstructionInitialization()。生成的构造函数会在赋值完成后调用它；不需要额外初始化时，可以不实现这个接口。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("最小示例：根据参数生成标题", "构造参数 title 先写入 _title，回调再根据它生成 Heading。这个例子不需要服务容器：直接调用生成的构造函数也会执行回调。",
            """
            using Scaffold.DependencyInjection.Attributes;

            public partial class ArticleHeader : IAutomaticGeneration {
                [FromConstructorField] private readonly string _title;
                public string Heading { get; private set; } = string.Empty;

                [InjectionConstructor]
                public partial ArticleHeader(string title);

                public void ConstructionInitialization() {
                    Heading = _title.Trim();
                }
            }
            """),
        new("调用顺序", "生成器先给 [Inject] 字段赋值，再把构造参数写入 [FromConstructorField] 字段和 [FromConstructorProperty] 属性，最后通过接口调用 ConstructionInitialization()。构造函数返回时即可读取结果，不要再手动调用一次。",
            """
            var article = new ArticleHeader("  入门指南  ");
            Console.WriteLine(article.Heading);
            """),
        new("接口与特性的分工", "IAutomaticGeneration 是回调接口，不负责生成构造函数或注册服务。[InjectionConstructor] 要标在分号结尾的 partial 构造函数声明上，类也必须是 partial。只有 [ScaffoldConstructor] 或只有接口，都不会让手写构造函数自动执行回调。生成器通过接口调用，因此也支持显式接口实现。"),
        new("什么时候不该用这个回调？", "它在构造时执行，不会在每次导航到已有 VM 时重跑。每次进入页面都要刷新的内容，应放在 OnNavigatedTo。对于 [Inject(Lazy = true)] 字段，此时只有 Voluntarily<T> 包装器已就绪；如果希望继续延迟解析，就不要在回调里读取 Value。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}