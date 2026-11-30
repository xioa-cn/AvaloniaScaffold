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
[Description("添加权限")]
[PageRouter<Control, DiDocsPage>(Target = "DynamicAuthDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(AuthorizationDocsDynamicAuthViewModel))]
public partial class AuthorizationDocsDynamicAuthViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(AuthorizationDocsDynamicAuthViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public AuthorizationDocsDynamicAuthViewModel() { }

    public string PageTitle => "权限管理文档";
    public string Breadcrumb => "开发文档  /  动态权限  /  添加权限";
    public string Title => "添加权限";
    public string Summary => "先定义系统能识别的权限等级，再把等级分配给用户。比如新建“操作员”并不会自动开放设备页面或重置按钮；哪些等级能进页面、能点按钮，分别在第二章和第三章配置。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("新增权限等级", "在等级管理页选择新增，填写未使用的等级值（例如 10）、名称“操作员”和可选说明，然后保存。AuthViewModel 调用 CreateGradeAsync；服务检查表结构、登记新增并提交。Level 有唯一索引，不能重复，名称不能留空。"),
        new("把等级分配给用户", "通过 SetUserGradeAsync 传入已有用户的主键和新等级的 Level。服务会确认用户与等级都存在，再更新用户记录；第二个参数不是等级记录的自增 Id。下例假定等级值 10 已存在，permissions 是已注入的 IAuthorizationPermissionService。",
            "await permissions.SetUserGradeAsync(userId, 10);"),
        new("确认等级，区分等级和授权", "用该普通账号重新登录，页面与按钮规则按当前用户的 Level 精确匹配。允许等级 10 不等于允许所有大于 10 的等级。编辑等级可改名称和说明；仍有用户引用的等级不能直接删除。验证页面和按钮规则时不要用超级用户，它走单独的放行分支。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
