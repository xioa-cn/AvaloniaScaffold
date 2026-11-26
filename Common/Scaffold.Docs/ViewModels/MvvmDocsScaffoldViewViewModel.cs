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
[Description("ScaffoldView：页面指定 ViewModel")]
[PageRouter<Control, DiDocsPage>(Target = "ScaffoldViewDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsScaffoldViewViewModel))]
public partial class MvvmDocsScaffoldViewViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsScaffoldViewViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsScaffoldViewViewModel() { }

    public string PageTitle => "MVVM 开发文档";
    public string Breadcrumb => "开发文档  /  页面绑定";
    public string Title => "[ScaffoldView<TDataContext>]：由页面指定 ViewModel";
    public string Summary => "一个页面固定使用一种 VM 时，把 [ScaffoldView] 标在页面的 partial 类上。它不注册页面或 VM，而是生成绑定逻辑：页面导航时从页面所属容器取出 VM，再决定把什么对象交给 XAML。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("以 ModulePage 为例：先找页面，再找 VM", "下面截取模块配置页的声明。PageRouter 的 ContainerName 选容器，ServiceKey 选该容器中的页面；ScaffoldView 的泛型参数和构造参数 keyed 则选同一容器中的 VM。这里页面键是 ModulePage，VM 键是 ModulePageViewModel，两者不必相同。",
            """
            [Component]
            [ScaffoldView<ModulePageViewModel>(nameof(ModulePageViewModel))]
            [PageRouter<Control, ModulePage>(Target = nameof(ModulePage),
                ContainerName = ScaffoldFoundationViewsCfg.Module, ServiceKey = nameof(ModulePage))]
            public partial class ModulePage : UserControl { }
            """),
        new("keyed 必须匹配 VM 的 DI 注册", "对于上面的页面，生成的 SetDataContext 等价于下面两行。省略 keyed 或传 null 时，用的是 GetRequiredService<ModulePageViewModel>()；空字符串仍然是键。类型或键未注册时会在解析阶段报错，不会自动 new 一个 VM，也不会回退到另一个容器。",
            """
            var vm = serviceProvider.GetRequiredKeyedService<ModulePageViewModel>(nameof(ModulePageViewModel));
            this.DataContext = vm;
            """),
        new("PropertyName：只把 VM 的一个属性交给页面", "例如页面只编辑工作区里的草稿。下面假设 WorkspaceViewModel 已按具体类型无键注册，DraftPage 已配置页面注册。给 VM 的 partial 类加 [PropertiesSource]（或自行实现 IProperties），生成器就能按名称取出 Draft。不写 PropertyName 时绑定整个 WorkspaceViewModel；写了以后绑定 Draft 本身，XAML 应写 {Binding Title}，而不是 {Binding Draft.Title}。",
            """
            public record DraftModel(string Title);

            [PropertiesSource]
            public partial class WorkspaceViewModel {
                public DraftModel Draft { get; } = new("未命名草稿");
            }

            [ScaffoldView<WorkspaceViewModel>(PropertyName = nameof(WorkspaceViewModel.Draft))]
            public partial class DraftPage : UserControl { }
            """),
        new("IScaffoldDataContext：谁设置，谁读取？", "页面导航在解析出页面后，通过这个接口调用 SetDataContext，并传入刚用于解析页面的 provider。GetDataContext 返回页面此刻实际的 DataContext，不会重新解析 VM；上例返回 DraftModel。映射是设置时取一次值，不是对 VM.Draft 的持续绑定。单独 new 页面也不会触发这个接口；以下是需要手动初始化页面时的调用方式。",
            """
            var binding = (IScaffoldDataContext)page;
            binding.SetDataContext(pageProvider);
            var currentContext = binding.GetDataContext();
            """),
        new("不要与 VM 主导的导航混用", "ModulePage 这类固定 VM 的页面适合使用 ScaffoldView。若多个 VM 共享 DiDocsPage，则应由各 VM 的路由和 IPageViewModel<DiDocsPage> 指定页面；这条路径通过 VM 初始化 DataContext，不再调用页面的 IScaffoldDataContext.SetDataContext。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
