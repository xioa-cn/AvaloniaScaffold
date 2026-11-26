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
[Description("ModuleName 特性文档")]
[PageRouter<Control, DiDocsPage>(Target = "ModuleNameDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsModuleNameViewModel))]
public partial class ScaffoldDocsModuleNameViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsModuleNameViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsModuleNameViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块注册";
    public string Title => "用 [ModuleName] 指定模块名称";
    public string Summary => "宿主按名称定位模块：[ModuleName] 提供查找用的键，[SingletonModule] 提供这个键对应的模块实例。页面路由可以复用生成的名称常量，不必在每个页面重复填写字符串。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("给模块命名", "以文档模块为例：把两个特性写在继承 ScaffoldModule 的 partial 类上。Scaffold.Docs 是宿主使用的模块名，可以包含点号；DocsModuleCfg 是生成的 C# 配置类名。下面只展示模块声明，生命周期方法保持不变。",
            """
            using Scaffold.DiProvider.Attributes;
            using Scaffold.DiProvider.Gen;
            using Scaffold.Mvvm.Module;

            [SingletonModule]
            [ModuleName("Scaffold.Docs", GeneratorClassName = "DocsModuleCfg")]
            public partial class DocsModule : ScaffoldModule { }
            """),
        new("读取生成的模块名", "生成器会在模块所在的命名空间生成下面的配置类，无需手写。GeneratorClassName 可以省略：例如程序集名为 Scaffold.Docs 时，默认类名是 ScaffoldDocsCfg。修改配置类名不会改变宿主使用的模块名。",
            """
            public static class DocsModuleCfg {
                public const string Module = "Scaffold.Docs";
            }
            """),
        new("在页面路由中复用常量", "这是本文档的路由声明。ContainerName 指定从哪个模块容器解析页面和 ViewModel，所以填写 DocsModuleCfg.Module；Target 是导航时使用的页面路由名，不是模块名。多个页面可以使用同一个 ContainerName。",
            """
            [PageRouter<Control, DiDocsPage>(Target = "ModuleNameDocs", ContainerName = DocsModuleCfg.Module,
                ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsModuleNameViewModel))]
            """),
        new("名称冲突时检查什么？", "模块名不能是空白。宿主生成定位表时按大小写区分名称；两个模块使用完全相同的名称会导致编译报错。若报错指向 GeneratorClassName，请使用合法的 C# 类名，不要取名 Module，也不要与模块命名空间中已有的类型或命名空间重名。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
