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
[Description("module.config 模块配置文档")]
[PageRouter<Control, DiDocsPage>(Target = "ModuleConfigDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsModuleConfigViewModel))]
public partial class ScaffoldDocsModuleConfigViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsModuleConfigViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsModuleConfigViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块注册";
    public string Title => "用 module.config 启用模块并命名子容器";
    public string Summary => "宿主能发现一个模块，不等于会启动它。module.config 从宿主的模块定位表中选择要启用的模块，并指定每个模块的服务应注册到哪个子容器。它不负责查找或加载 DLL。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("在现有配置中启用文档模块", "假设宿主已经引用并能定位 Scaffold.Docs，下面的完整示例保留原有 Common，同时启用文档模块。根节点只能是 ScaffoldModules；每个 Container 必须且只能包含一个 Module。要停用某项，移除对应的整个 Container，而不是留下空节点。",
            """
            <?xml version="1.0" encoding="utf-8"?>
            <ScaffoldModules>
                <Container Name="Common">
                    <Module Name="Common" />
                </Container>
                <Container Name="Scaffold.Docs">
                    <Module Name="Scaffold.Docs" />
                </Container>
            </ScaffoldModules>
            """, Language: "XML"),
        new("两个 Name 各自匹配什么？", "内层 Module.Name 是定位模块的键，必须匹配模块类的 [ModuleName]，不是模块类名。外层 Container.Name 是运行时子容器名，必须唯一。两者可以不同；上例使用相同的值，是因为 Docs 的 [PageRouter] 用 DocsModuleCfg.Module 作为 ContainerName。若只改外层名字，模块仍可被找到，但页面会向原容器名请求服务。名称区分大小写，均不能为空白。"),
        new("确保运行和发布目录都有配置", "AddUsingModule() 默认读取 AppContext.BaseDirectory 下的 module.config，不是解决方案根目录中的文件。宿主项目用下面的设置把文件复制到构建和发布目录；也可以向 AddUsingModule 传入明确的文件路径。",
            """
            <ItemGroup>
              <None Update="module.config"
                    CopyToOutputDirectory="PreserveNewest"
                    CopyToPublishDirectory="PreserveNewest" />
            </ItemGroup>
            """, Language: "XML"),
        new("改了配置但没有生效？", "先检查启动时实际读取的文件。AddUsingModule 读取并校验 XML；BuildUsingModules 根据配置筛选模块，UseModule 再创建子容器并初始化。修改文件后需重新启动。若提示容器名称重复，检查外层 Name；若提示模块未找到或未启用，检查内层 Name、宿主项目引用及模块定位表，而不是修改页面路由。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
