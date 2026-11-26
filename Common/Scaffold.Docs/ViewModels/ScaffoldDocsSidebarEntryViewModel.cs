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
[Description("从模块页面到侧栏入口")]
[PageRouter<Control, DiDocsPage>(Target = "SidebarEntryDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsSidebarEntryViewModel))]
public partial class ScaffoldDocsSidebarEntryViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsSidebarEntryViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsSidebarEntryViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块导航";
    public string Title => "从模块页面到侧栏入口";
    public string Summary => "[PageRouter] 告诉导航服务去哪里，INavIcon 决定已有入口用什么图标；两者都不创建菜单。下面把本文档放进“开发文档”分组：先启用模块，再注册目标，最后用 router.json 决定入口的位置和标题。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("1 · 启用页面所属的容器", "宿主需要先能定位 DocsModule。若尚未启用，在 module.config 的 ScaffoldModules 根节点内追加下面的配置，保留已有模块。内层 Module.Name 对应 [ModuleName]；外层 Container.Name 才是稍后写到侧栏 module 字段的值。示例中两者恰好同名。",
            """
            <Container Name="Scaffold.Docs">
                <Module Name="Scaffold.Docs" />
            </Container>
            """, Language: "XML"),
        new("2 · 确认注册的是本文档，而不是共用页面名", "这是本文档 ViewModel 上的路由声明。DocsModule 在 OnInitialized 中调用 RegisterDocsModuleRoutes() 后，SidebarEntryDocs 才会进入路由表。DiDocsPage 是共用页面的 DI 键；ViewModelKey 只负责解析本文档的 ViewModel，不写进侧栏配置。",
            """
            [PageRouter<Control, DiDocsPage>(Target = "SidebarEntryDocs", ContainerName = DocsModuleCfg.Module,
                ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsSidebarEntryViewModel))]
            """),
        new("3 · 在 router.json 中添加菜单项", "将下面的分组对象追加到 router.json 的 groups 数组。如果已有“开发文档”分组，只追加 items 中的条目，不要替换整份文件。title 是显示文本；module、target、serviceKey 必须分别等于已注册的 ContainerName、Target、ServiceKey，大小写也要一致。无键路由应省略 serviceKey，不要填空字符串。",
            """
            {
              "title": "开发文档",
              "items": [
                {
                  "title": "从模块页面到侧栏入口",
                  "module": "Scaffold.Docs",
                  "target": "SidebarEntryDocs",
                  "serviceKey": "DiDocsPage"
                }
              ]
            }
            """, Language: "JSON"),
        new("4 · 图标是可选项", "宿主先按 module 找到模块实例，再调用 INavIcon.Icon(\"SidebarEntryDocs\")。没有实现接口或返回 null 都会使用默认图标，不会阻止导航。想自定义图标，应在模块的 Icon 方法中匹配 SidebarEntryDocs，而不是菜单标题或 DiDocsPage。"),
        new("按现象排查", "看不到入口：确认运行目录的 router.json 已包含该项（宿主从 AppContext.BaseDirectory 读取），并检查分组、搜索过滤和当前用户权限。看到入口但不可点击：确认模块已启用、注册方法已执行，再逐字对照 module、target、serviceKey。可以点击但打开页面时解析失败：检查页面和 ViewModel 是否以各自的服务类型和键注册在该子容器内。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
