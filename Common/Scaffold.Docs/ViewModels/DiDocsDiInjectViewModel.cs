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
[Description("Inject Attribute Docs")]
[PageRouter<Control, DiDocsPage>(Target = "InjectDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DiDocsDiInjectViewModel))]
public partial class DiDocsDiInjectViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsDiInjectViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DiDocsDiInjectViewModel() { }

    public string PageTitle => "依赖注入文档";
    public string Breadcrumb => "开发文档  /  字段注入";
    public string Title => "用 [Inject] 从模块容器注入字段";
    public string Summary => "[Service] 负责注册服务，[Inject] 负责使用已注册的服务。生成器在构造函数中按字段类型查找依赖，并将结果写入 readonly 字段。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("从指定容器读取服务", "假设 Docs 模块容器已构建，并按 IDocumentCatalog 注册了服务。[FromContainer] 选容器，[Inject] 选字段；不写键时查找无键注册。构造函数只声明，不手写函数体。",
            """
            using Scaffold.DependencyInjection.Attributes;

            public interface IDocumentCatalog { }

            public partial class DocumentReader {
                [Inject, FromContainer("Docs")]
                private readonly IDocumentCatalog? _catalog;

                [InjectionConstructor]
                public partial DocumentReader();
            }
            """),
        new("用键选择实现", "如果同一容器中按接口注册了多个实现，在字段上添加 [InjectKey]。这里的 Docs 是容器名，local 是注册服务时的键。生成代码使用 GetKeyedService，而不是 GetRequiredKeyedService；容器存在但类型或键未注册时，引用类型的结果为 null。",
            """
            [Inject, FromContainer("Docs"), InjectKey("local")]
            private readonly IDocumentCatalog? _localCatalog;
            """),
        new("首次使用时再解析", "需要按需加载时，将字段改为 Voluntarily<T> 并设置 Lazy = true。构造对象时只创建包装器，第一次读取 Value 才访问容器；之后再读取同一个包装器，会复用首次结果。",
            """
            [Inject(Lazy = true), FromContainer("Docs"), InjectKey("local")]
            private readonly Voluntarily<IDocumentCatalog?> _lazyCatalog;

            public IDocumentCatalog? Catalog => _lazyCatalog.Value;
            """),
        new("区分两个构造函数特性", "[InjectionConstructor] 生成构造函数体；如果还希望容器能创建 DocumentReader，则在类上加 [Service]，在同一个构造函数上再加 [ScaffoldConstructor]。"),
        new("注入完成后：IAutomaticGeneration", "这个接口是可选的，不实现也能使用 [Inject]。生成的构造函数先给 [Inject] 字段赋值，再把构造参数赋给对应的属性或字段，最后才调用 ConstructionInitialization()，不需要手动调用。沿用前面的 IDocumentCatalog 示例：如果目录服务是必需的，可以在回调中检查它是否已注册。延迟注入此时只创建了包装器；读取 Value 才会解析服务。",
            """
            using System;
            using Scaffold.DependencyInjection.Attributes;

            public partial class DocumentReader : IAutomaticGeneration {
                [Inject, FromContainer("Docs")]
                private readonly IDocumentCatalog? _catalog;

                [InjectionConstructor]
                public partial DocumentReader();

                public void ConstructionInitialization() {
                    if (_catalog is null)
                        throw new InvalidOperationException("Docs 容器未注册 IDocumentCatalog。");
                }
            }
            """),
        new("检查生成错误", "SDI021：保留一个标有 [InjectionConstructor] 的 partial 构造函数，以分号结束。SDI022：字段必须是以 _ 开头的实例 readonly 字段，不能同时标记 [FromConstructorField]。SDI025：检查 [FromContainer] 的容器名。SDI026：Lazy = true 时使用 Voluntarily<T>，而不是 T 或 Lazy<T>。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}