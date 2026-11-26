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
[Description("router.json 侧栏配置文档")]
[PageRouter<Control, DiDocsPage>(Target = "RouterJsonDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsRouterJsonViewModel))]
public partial class ScaffoldDocsRouterJsonViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsRouterJsonViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsRouterJsonViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块导航";
    public string Title => "router.json：配置侧栏菜单和设置页权限";
    public string Summary => "router.json 描述宿主的菜单，不是路由注册表。用 groups 编排业务入口，用 settings 为已有的设置页指定允许访问的用户等级。仅修改这份文件不会加载模块、注册页面或改变服务键。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("一份完整配置", "假设文档模块已经启用，下面的 groups 示例把本文放进“开发文档 → 配置文件”。settings 保留宿主随附的六个条目，每项只写 target。添加普通菜单时只需合并 groups，无需修改 settings。字段名使用小驼峰。",
            """
            {
              "brand": "管理门户",
              "brandTitles": { "en_us": "Admin Portal" },
              "groups": [
                {
                  "title": "开发文档",
                  "titles": { "en_us": "Developer Docs" },
                  "items": [
                    {
                      "title": "配置文件",
                      "items": [
                        {
                          "title": "侧栏配置",
                          "module": "Scaffold.Docs",
                          "target": "RouterJsonDocs",
                          "serviceKey": "DiDocsPage"
                        }
                      ]
                    }
                  ]
                }
              ],
              "settings": [
                { "target": "SettingsAuthPage" },
                { "target": "UserPage" },
                { "target": "RoutePage" },
                { "target": "AuthPage" },
                { "target": "BtnAuthPage" },
                { "target": "Themes" }
              ]
            }
            """, Language: "JSON"),
        new("品牌、分组与标题", "brand 是宿主显示的品牌文字，不是模块名。brandTitles 为品牌提供译文，分组和菜单项则使用 title 与可选的 titles。即使有译文，也要保留非空的默认 title。groups 是顶层分组数组，每个分组通过 items 列出下一级。"),
        new("文件夹和可点击的页面", "菜单项有非空 items 数组时是文件夹，可以继续嵌套；只有 title 和空 items 并不会创建空文件夹，而会被当作缺少 module、target 的页面项。叶子项的 module 对应 module.config 中的子容器名；target 对应 PageRouter.Target；serviceKey 对应页面的 DI 键，而不是 ViewModelKey。无键注册时省略 serviceKey。"),
        new("allowedLevels：按用户等级显示入口", "普通菜单项也可设置 allowedLevels。数组列的是允许的等级值，不是最低等级：[1, 2] 不包括等级 3。省略表示不额外限制等级，空数组则不匹配任何普通用户；超级用户不受此限制。宿主保留的超级用户专用页面不能靠填写等级开放。"),
        new("settings 不是第二份菜单", "设置页由宿主内置目录提供。settings 按 target 查找权限规则，不决定设置页的标题、容器、排列顺序或是否存在。只有要额外限制某个设置页的用户等级时，才在对应条目中添加 allowedLevels。省略 UserPage 不会移除该页；同一个 target 不要写两次。新增业务页面应放在 groups，不要放进 settings；内置设置目标也会从普通分组中过滤掉。"),
        new("文件位置与排查", "源码中的配置在 ScaffoldStartup/router.json，构建和发布时会复制到输出目录；宿主实际读取 AppContext.BaseDirectory 下的 router.json。改动没有出现，先确认运行的是哪份文件，再检查 JSON、分组和权限。条目已显示却不可点击，则核对模块是否启用，以及 target、module、serviceKey 是否与已注册路由完全一致。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
