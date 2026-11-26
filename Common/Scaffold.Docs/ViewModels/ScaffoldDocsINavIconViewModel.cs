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
[Description("INavIcon 接口文档")]
[PageRouter<Control, DiDocsPage>(Target = "INavIconDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsINavIconViewModel))]
public partial class ScaffoldDocsINavIconViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsINavIconViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsINavIconViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块导航";
    public string Title => "用 INavIcon 为导航项设置图标";
    public string Summary => "INavIcon 是模块可以选择实现的接口。宿主读取侧栏和设置项时，先找到所属模块，再把导航项的 Target 传给 Icon。模块可以为每个目标返回不同的图形，也可以返回 null 使用宿主的默认图标。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("在模块的 .Icon.cs 中实现", "模块创建向导已生成 .Icon.cs 时，修改已有的 Icon 方法即可，不要再声明一个。以下示例让本文档和 PageRouter 文档共用一个图标；其他目标交给宿主处理。匹配的是路由常量，而不是共享页面 DiDocsPage 的名字。",
            """
            using Avalonia.Media;
            using Scaffold.Mvvm.Desktops;

            namespace Scaffold.Modules.Scaffold.Docs;

            public partial class DocsModule : INavIcon {
                private static readonly Geometry DocumentIcon = Geometry.Parse(
                    "M4,2 H14 L20,8 V22 H4 Z M14,2 V8 H20");

                public Geometry? Icon(string navKeyed) => navKeyed switch {
                    ScaffoldDocsGenRoute.INavIconDocs or ScaffoldDocsGenRoute.PageRouterDocs => DocumentIcon,
                    _ => null
                };
            }
            """),
        new("为什么一直显示默认图标？", "以本文档为例：模块名是 Scaffold.Docs，页面服务键是 DiDocsPage，但 Icon 收到的是 INavIconDocs。如果只比较 DocsModuleCfg.Module，就不会命中这个导航项。只有 Target 本身等于模块名时，这种比较才会命中。"),
        new("图标与导航注册是两件事", "宿主在模块没有实现 INavIcon 或 Icon 返回 null 时使用默认图标。返回图形不会创建侧栏项，也不会注册路由。如果图标正常但页面打不开，应检查导航项的 Target、模块容器和服务键是否与路由注册一致。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
