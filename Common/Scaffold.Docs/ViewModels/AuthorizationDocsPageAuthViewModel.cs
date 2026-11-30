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
[Description("页面级权限")]
[PageRouter<Control, DiDocsPage>(Target = "PageAuthDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(AuthorizationDocsPageAuthViewModel))]
public partial class AuthorizationDocsPageAuthViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(AuthorizationDocsPageAuthViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public AuthorizationDocsPageAuthViewModel() { }

    public string PageTitle => "权限管理文档";
    public string Breadcrumb => "开发文档  /  动态权限  /  页面级权限";
    public string Title => "页面级权限";
    public string Summary => "要让操作员看见某个菜单入口，应配置页面路由，而不是修改页面上的按钮。普通菜单项和内置设置入口都按目标页面匹配，但规则写在不同位置。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("为普通页面设置允许等级", "在路由管理中选择对应菜单项，启用等级限制并保存，或在 router.json 中该菜单项下配置 allowedLevels。下面是菜单项的字段节选：等级 10 和 20 可以看到入口，其他普通用户不匹配。省略字段表示不额外限制等级，空数组表示不允许任何普通用户。",
            "\"allowedLevels\": [10, 20]", "JSON"),
        new("内置设置页面与保留入口", "普通菜单规则位于 groups 的菜单项；内置设置页按 settings 中的 target 查找规则。SettingsAuthPage、ModulePage 和 LoggerSettingsPage 是宿主保留给超级用户的入口，不能通过配置普通用户等级开放。"),
        new("用两个普通账号验证", "分别用等级 10 和不在列表中的账号登录，检查同一菜单入口的可见性。如果前者看得见页面但按钮仍是灰色，说明要检查按钮级权限或命令自身的执行条件，而不是扩大页面允许列表。入口可见性不代替业务操作本身的授权检查。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
