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
[Description("DependencyGraph 特性文档")]
[PageRouter<Control, DiDocsPage>(Target = "DependencyGraphDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsDependencyGraphViewModel))]
public partial class ScaffoldDocsDependencyGraphViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsDependencyGraphViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsDependencyGraphViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块依赖";
    public string Title => "用 [DependencyGraph] 生成模块依赖清单";
    public string Summary => "想知道一个页面以什么服务类型、什么键注册？[DependencyGraph] 在编译时把当前项目的容器服务、页面和可识别的导航注册写入 Markdown。它不是项目引用关系图，也不会改变运行时注册。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("指定清单文件", "先在模块的 .csproj 旁创建空文件 DependencyGraph.md，再把特性加在已有模块类上。RelativePath 相对于模块项目目录，而不是解决方案根目录；省略时默认为 ./DependencyGraph.md。编译会更新文件内容，请勿把手写说明放在这份文件中。",
            """
            using Scaffold.DependencyInjection.Attributes;

            [DependencyGraph(RelativePath = "./DependencyGraph.md")]
            public partial class DocsModule { }
            """),
        new("让生成器找到项目目录", "模块项目需要将 Scaffold.DiProvider.Gen 作为 Analyzer 引用。手动配置项目时，可在 .csproj 中公开项目目录属性，做法与 Scaffold.Docs 相同。",
            """
            <ItemGroup>
              <CompilerVisibleProperty Include="MSBuildProjectDirectory" />
            </ItemGroup>
            """, Language: "XML"),
        new("用清单排查页面解析失败", "以 DiDocsPage 为例：在“页面 / 视图控件”表找到页面，再到“容器服务”表核对。文档模块将它注册为 Control，注册方式是 AddKeyedTransient，键是 DiDocsPage。如果路由使用了其他服务类型或键，就应核对路由声明和 DI 注册，而不是修改清单。表中的 N1、N2 等前缀可在“名称简写”中查到。"),
        new("区分静态分析和运行结果", "来源列没有标记表示手写注册；✓ 表示生成器发现了对注册扩展方法的调用，○ 表示未发现。✓ 不证明启动时一定执行过。导航路由表同时列出 Register 页面路由和 RegisterViewModel 路由。多个目标共用一个页面时，可以对照目标、ViewModel 和各自的服务键。"),
        new("出现 SDI032 时", "检查目标文件和父目录是否已经存在且文件可写。RelativePath 必须指向项目内的 .md 文件，不能使用绝对路径、越出项目目录或经过符号链接。生成器不会替你创建文件或目录。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
