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
[Description("按钮级权限")]
[PageRouter<Control, DiDocsPage>(Target = "ButtonAuthDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(AuthorizationDocsButtonAuthViewModel))]
public partial class AuthorizationDocsButtonAuthViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(AuthorizationDocsButtonAuthViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public AuthorizationDocsButtonAuthViewModel() { }

    public string PageTitle => "权限管理文档";
    public string Breadcrumb => "开发文档  /  动态权限  /  按钮级权限";
    public string Title => "按钮级权限";
    public string Summary => "用户可以进入演示页，不代表他可以重置数据。本章用 ResetButton 演示如何让同一页面上的控件按用户等级启用或禁用。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("AuthorizationScaffoldPage 是什么？", "这个特性标在页面的 .axaml.cs 类上，不是标在按钮或 ViewModel 上。它告诉生成器：把本页的具名交互控件纳入按钮权限管理。构造参数是保存规则时使用的页面标识，不是允许的等级。它不注册导航路由，也不决定谁能进入页面；现有 PageRouter 仍需保留。"),
        new("第一步：在页面类上标记授权路由", "以 BtnAuthDemoPage 为例，在原有页面声明上增加下面的特性即可。示例只展示与授权有关的部分，实际页面保留已有的组件、路由和构造函数注册。页面应是非嵌套、非泛型的 partial 类；授权标识不能为空，建议与 PageRouter.Target 使用同一稳定名称。自建模块可对照 Scaffold.Foundation.Views 的项目引用：Scaffold.Authorization 提供运行时类型，Scaffold.Authorization.Gen 作为 Analyzer 引用。",
            """
            using Scaffold.Authorization.AutoGen;

            [AuthorizationScaffoldPage(nameof(BtnAuthDemoPage))]
            public partial class BtnAuthDemoPage : UserControl {
                public BtnAuthDemoPage() => InitializeComponent();
            }
            """),
        new("第二步：在 AXAML 给要管理的控件命名", "AXAML 根节点的 x:Class 必须匹配页面类的完整名称。给实际按钮设置 x:Name；权限键是 ResetButton，不是显示文字“重置”，也不是 ResetCommand。生成器读取页面 AXAML 的 x:Name 或 Name，跳过模板、样式与资源字典内部的名字。Button、MenuItem、ToggleSwitch 等交互控件可纳入管理，普通 TextBlock 不会因为命名而成为权限项。",
            """
            <Button x:Name="ResetButton" Content="重置" Command="{Binding ResetCommand}" />
            """, "XML"),
        new("编译阶段：权限管理页为什么能列出按钮？", "AuthorizationGenerator 为标记的页面生成 .Authorization.g.cs，补上 IAuthorizationScaffoldPage 和 INavigationButtonAuthorization 的实现。生成的 RegisterButtonPermissions 是模块初始化方法：程序集初始化时便把授权路由和支持的控件名登记到 ButtonPermissionCatalog。因此不必先打开演示页，管理页就能从目录列出 ResetButton。目录只列出可配置项，不会自动授予权限。新增或重命名控件需要重新编译；只调整已有控件允许的等级则不需要。"),
        new("运行阶段：谁把规则应用到按钮？", "通过区域导航打开页面时，RegionNavigationService 识别 INavigationButtonAuthorization，并把目标模块的服务容器传给 PrepareButtonAuthorization。生成代码从中解析 IButtonPermissionRepository；ButtonAuthorizationState 再把规则应用到本页实际的控件实例。正常导航不需要在页面构造函数里手动查库或调用 LoadAuthorization。如果页面是自行创建并显示的，不能假定它已经走过这个导航步骤。"),
        new("实际配置：只允许指定等级重置", "在按钮权限管理页选择 BtnAuthDemoPage → ResetButton，启用限制，勾选允许的等级并保存。选择其他控件不会丢弃待保存修改；只有保存后才更新规则。保存时，BtnAuthViewModel 再次检查操作者：必须是超级用户，或当前用户的等级值等于已定义等级中的最小值；所选等级也必须仍然存在。这个管理权限检查不代表普通按钮有等级继承关系。"),
        new("不限制和一个等级都不选有什么区别？", "授权库用 AuthorizationButtonPermission 保存规则，以 Route 和 ControlName 为联合主键。关闭限制（Levels 为 null）会删除规则，此控件不再因等级被禁用；开启限制但不勾选等级会存入 []，所有普通用户都被拒绝；[10,20] 只允许这两个等级。控件名不是显示文字：改按钮标题不影响规则，但改 ResetButton 的名字或授权路由后，需要为新键重新配置。"),
        new("规则什么时候生效？", "导航准备页面时先禁用纳入管理的控件；页面挂到可视树后，按当前用户等级查询拒绝清单，再解除其余控件的权限限制。超级用户直接解除这层限制。保存按钮规则会在事务提交后按路由通知已打开的页面；当前登录用户变化也会触发重新判断。查询失败时保留禁用状态，旧异步结果不会覆盖新用户的结果。授权只解除权限层施加的禁用，不会强行覆盖命令 CanExecute 或页面本身的禁用条件。"),
        new("如何验证，权限边界在哪里？", "选两个不同等级的普通账号，只把其中一个等级加入 ResetButton 的允许列表。分别登录并进入演示页：两人都能看到页面时，应只有被允许者能在命令本身可执行时点击重置。若页面都看不到，先查菜单 allowedLevels；若按钮不出现在配置列表，查授权特性、AXAML 名称和控件类型。菜单隐藏、按钮禁用都是界面行为，敏感业务入口仍需自行校验操作者权限。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}