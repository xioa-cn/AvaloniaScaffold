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
[Description("ScaffoldConstructor 特性文档")]
[PageRouter<Control, DiDocsPage>(Target = "ScaffoldConstructorDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DiDocsDiScaffoldConstructorViewModel))]
public partial class DiDocsDiScaffoldConstructorViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsDiScaffoldConstructorViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DiDocsDiScaffoldConstructorViewModel() { }

    public string PageTitle => "依赖注入文档";
    public string Breadcrumb => "开发文档  /  容器注册";
    public string Title => "[ScaffoldConstructor]：容器怎样创建对象";
    public string Summary => "类上的 [Service] 或 [Component] 标明要注册谁，构造函数上的 [ScaffoldConstructor] 决定怎样创建它。编译器生成注册代码；模块调用注册方法后，容器才知道如何在解析服务时调用这个构造函数。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("声明服务：用什么类型和键找到它？", "示例把 DocumentCatalog 作为 IDocumentCatalog 注册，服务键是 docs。调用方按接口和 docs 查找目录；构造参数上的 local 是目录查找数据源时使用的另一个键。两个键分别属于不同的服务。",
            """
            public interface IDocumentSource { }
            public class LocalDocumentSource : IDocumentSource { }
            public interface IDocumentCatalog { }

            [Service]
            public class DocumentCatalog : IDocumentCatalog {
                public IDocumentSource Source { get; }

                [ScaffoldConstructor(ServiceType = typeof(IDocumentCatalog), ServiceKeyed = "docs",
                    ServiceLifetime = ServiceLifetime.Singleton)]
                public DocumentCatalog([FromKeyedServices("local")] IDocumentSource source) {
                    Source = source;
                }
            }
            """),
        new("三个选项分别控制什么？", "ServiceType 决定对外注册的类型：省略时按具体类注册，不会自动注册它实现的所有接口。ServiceKeyed 决定这项注册的键：null 或省略表示无键，空字符串仍然是一个键。ServiceLifetime 决定复用范围：默认 Transient 每次解析都新建；Scoped 在同一 DI 作用域内复用；Singleton 在当前容器内复用，不等于所有模块共享。"),
        new("在模块中执行注册", "把示例放在 Docs 模块时，在现有 RegisterTypes 中提供数据源，并调用一次生成的 AddDocsModule()。它将本项目生成的注册项加入传入的服务集合，此时并不创建 DocumentCatalog。标记特性只会生成方法，不会替宿主调用它；如果已有这行调用，新增服务后不必再加一次。",
            """
            public override void RegisterTypes(IServiceCollection services) {
                services.AddKeyedSingleton<IDocumentSource, LocalDocumentSource>("local");
                services.AddDocsModule();
            }
            """),
        new("从容器解析时，工厂怎样取参数？", "下面第一行是调用方在已构建的模块容器中实际使用的代码。第一次解析 docs 时，生成的工厂从当前 provider 按 local 取 IDocumentSource，再直接 new DocumentCatalog(source)，不通过反射重选构造函数。第二行读取同一单例，可以对照验证。",
            """
            var catalog = provider.GetRequiredKeyedService<IDocumentCatalog>("docs");
            var sameCatalog = provider.GetRequiredKeyedService<IDocumentCatalog>("docs");
            """),
        new("依赖没注册，会发生什么？", "普通构造参数使用当前 provider 的 GetRequiredService<T>()；显式带键的参数使用 GetRequiredKeyedService<T>(key)；IServiceProvider 本身直接取工厂的 provider。可空声明或参数默认值都不会让生成器跳过解析。若报错找不到 IDocumentCatalog，先核对 AddDocsModule、注册类型和 docs 键；若报错找不到 IDocumentSource，则检查当前容器中的 local 注册。"),
        new("与 [InjectionConstructor] 的区别", "[ScaffoldConstructor] 负责生成 DI 注册工厂，只选一个构造函数，可以像示例一样自己写函数体。[InjectionConstructor] 用于让生成器实现 partial 构造函数体，例如给 [Inject] 字段赋值；普通构造函数注册不要求使用它。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
