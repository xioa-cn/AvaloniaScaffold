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
[Description("InjectionConstructor 特性文档")]
[PageRouter<Control, DiDocsPage>(Target = "InjectionConstructorDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DiDocsDiInjectionConstructorViewModel))]
public partial class DiDocsDiInjectionConstructorViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsDiInjectionConstructorViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DiDocsDiInjectionConstructorViewModel() { }

    public string PageTitle => "依赖注入文档";
    public string Breadcrumb => "开发文档  /  构造函数注入";
    public string Title => "[InjectionConstructor]：自动生成构造函数体";
    public string Summary => "想省掉构造函数里重复的成员赋值，用 [InjectionConstructor]；想让容器通过某个构造函数创建服务，用 [ScaffoldConstructor]。两者解决的是不同问题，也可以标在同一个构造函数上。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("先看一个不需要容器的例子", "类型声明为 partial，只保留一个带 [InjectionConstructor] 的 partial 构造函数，以分号结束，不手写函数体。这里直接 new 对象也会运行生成的赋值逻辑；两个 FromConstructor 特性只是从实参取值，不会查找服务。",
            """
            using Scaffold.DependencyInjection.Attributes;

            public partial class DocumentHeader {
                [FromConstructorField] private readonly string _title;
                [FromConstructorProperty] public long PageCount { get; private init; }

                [InjectionConstructor]
                public partial DocumentHeader(string title, int pageCount);

                public string Caption => $"{_title}（{PageCount} 页）";
            }
            """),
        new("字段与属性各自怎样匹配？", "字段必须是以 _ 开头的非静态、非 const 字段，可以是 readonly。去掉第一个下划线后精确匹配参数名：_title 对应 title。属性必须是大写字母开头、有 set 或 init 的实例属性；只把首字母转为小写：PageCount 对应 pageCount，URL 对应 uRL 而不是 url。名字匹配区分大小写，不按参数位置，也不按类型猜测。"),
        new("类型匹配看赋值方向", "下面是示例生成的两条赋值。参数类型必须能隐式转换为成员类型，不要求完全相同：int 参数能赋给 long 属性；反过来，long 参数不能直接赋给 int 属性。参数缺失、是 out 参数或需要显式强转，都会导致生成失败。",
            """
            this._title = title;
            this.PageCount = pageCount;
            """),
        new("赋值顺序：什么时候能使用所有成员？", "第一步处理 [Inject] 字段（延迟注入此时只创建包装器）；第二步把构造参数赋给 [FromConstructorField] 字段和 [FromConstructorProperty] 属性；最后，如果类型实现 IAutomaticGeneration，调用 ConstructionInitialization()。需要同时读取多个已赋值成员的初始化逻辑放在这个回调里，不要依赖某个属性 setter 比另一个成员先执行。"),
        new("什么时候两个特性都写？", "如果构造函数体由生成器实现，同时又要通过模块的生成注册方法把这个类型交给 DI，就在同一声明上写两个特性。下例假设 IDocumentCatalog 已在当前模块按接口无键注册：容器的注册工厂负责取 catalog，生成的构造函数体只负责把它赋给 _catalog。模块仍需调用对应的 Add…Module() 注册扩展。若手写构造函数体，只保留 [ScaffoldConstructor] 即可。",
            """
            [Service]
            public partial class DocumentReader {
                [FromConstructorField] private readonly IDocumentCatalog _catalog;

                [ScaffoldConstructor]
                [InjectionConstructor]
                public partial DocumentReader(IDocumentCatalog catalog);
            }
            """)
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
