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
[Description("IRegionManager：从 VM 打开另一个页面")]
[PageRouter<Control, DiDocsPage>(Target = "RegionManagerDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsRegionManagerViewModel))]
public partial class MvvmDocsRegionManagerViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsRegionManagerViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsRegionManagerViewModel() { }

    public string PageTitle => "区域导航文档";
    public string Breadcrumb => "开发文档  /  区域导航";
    public string Title => "IRegionManager：管理区域、装入视图与请求导航";
    public string Summary => "区域名决定显示在哪里，Target 决定打开什么。先用阅读区示例跑通导航，再按任务查阅完整接口：查询或创建区域、隔离窗口、列出路由、预置视图、加入现成实例，以及用回调或 await 获取导航结果。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("1 · 在宿主 XAML 留一个区域", "在宿主页面中放置以下内容，并让它的 DataContext 指向下一节的 DocsShellViewModel。RegionName 是 RegionManager 的附加属性，不是控件的 x:Name。给空的 ContentControl 设置它即可，不要再设置 Content 或手动创建同名区域。控件进入逻辑树时才会挂载区域，移出时解除挂载。",
            """
            <StackPanel xmlns:regions="using:Scaffold.Mvvm.Region.Services">
                <Button Content="阅读命令文档" Command="{Binding OpenCommandsCommand}" />
                <TextBlock Text="{Binding Status}" />
                <ContentControl regions:RegionManager.RegionName="DocsReader" />
            </StackPanel>
            """, Language: "XML"),
        new("2 · 从按钮命令发起导航", "示例 VM 放在 Docs 模块，通过构造函数接收共享 IRegionManager。宿主区域没有指定局部管理器时，也使用这个共享实例。按钮命令在 UI 线程上发起请求。假定 Docs 模块已经启用并完成路由注册；使用生成的路由常量，不用 new 页面，也不用把页面服务键传给区域。",
            """
            using CommunityToolkit.Mvvm.ComponentModel;
            using CommunityToolkit.Mvvm.Input;
            using Scaffold.DiProvider.Attributes;
            using Scaffold.DiProvider.Gen;
            using Scaffold.Modules.Scaffold.Docs;
            using Scaffold.Mvvm.Mvvm;
            using Scaffold.Mvvm.Region;

            [Service]
            public partial class DocsShellViewModel : ViewModelBase {
                private readonly IRegionManager _regions;

                [ScaffoldConstructor]
                public DocsShellViewModel(IRegionManager regions) => _regions = regions;

                [ObservableProperty] public partial string Status { get; set; } = "";

                [RelayCommand]
                private void OpenCommands() {
                    _regions.RequestNavigate("DocsReader", ScaffoldDocsGenRoute.RelayCommandDocs, result => {
                        Status = result.Result == true ? "已打开命令文档"
                            : result.Error?.Message ?? "导航未完成";
                    });
                }
            }
            """),
        new("3 · 用返回值和回调定位问题", "RequestNavigate 返回 false，表示当前管理器没有 DocsReader，回调也会收到失败结果：检查控件是否已挂载、名称是否一致，以及 VM 是否用了另一个局部管理器。返回 true 只表示区域存在，不保证页面已打开；最终以回调的 Result 为准。如果区域存在但打开失败，检查 Error、目标路由是否注册、页面和 VM 能否从模块容器解析。取消导航也不等于区域不存在。"),
        new("试一次：只换文章，不换区域", "保持 DocsReader 不变，把第二个参数从 RelayCommandDocs 换为 PropertiesSourceDocs，就会在同一位置打开另一篇文章。若把两个参数反过来，管理器会先查找名叫 RelayCommandDocs 的区域，而不会尝试把它当作页面打开。Scaffold.Docs 是模块容器名，DiDocsPage 是页面服务键，都不能代替这里的区域名或文章 Target。",
            """
            _regions.RequestNavigate("DocsReader", ScaffoldDocsGenRoute.PropertiesSourceDocs,
                result => Status = result.Result == true ? "已打开属性文档" : result.Error?.Message ?? "导航未完成");
            """),
        new("Regions：我现在能向哪些区域导航？", "Regions 是当前管理器的活动区域集合，不是路由表。名称区分大小写；按名称索引前可先检查是否存在，也可遍历集合。Regions.Add(name, region) 登记已有区域，拒绝重复名称或实例；Regions.Remove(name) 只移除登记，不负责释放视图。XAML 挂载的区域通常让宿主管理其加入和移除。",
            """
            foreach (var region in _regions.Regions) Console.WriteLine(region.Name);
            if (_regions.Regions.ContainsRegionWithName("DocsReader")) {
                var reader = _regions.Regions["DocsReader"];
                var history = reader.NavigationService.Journal;
            }
            """),
        new("CreateRegion：在代码中创建区域", "需要以代码管理区域而非使用 XAML 挂载点时，在 UI 线程调用 CreateRegion(name)。它创建并登记一个区域，带有自己的导航服务和历史；返回时已可在 Regions 中查到，但不会自动生成屏幕上的控件。不要再对同一名称调用 Regions.Add，也不要与同名 XAML 挂载点同时使用。",
            """
            var preview = _regions.CreateRegion("CodePreview");
            var navigation = preview.NavigationService;
            """),
        new("CreateRegionManager：两个窗口可以各有一个 DocsReader", "局部管理器与原管理器共享路由注册表，但不共享 Regions 或按区域预置的视图工厂，也不创建 DI 子容器。在窗口挂载前把局部管理器设在根控件上，后代区域会继承它；向这个窗口导航的 VM 也要使用同一个 local，而不是默认共享管理器。",
            """
            var local = _regions.CreateRegionManager();
            RegionManager.SetRegionManager(window, local);
            """),
        new("GetRegisteredModuleRoutes：能打开哪些模块目标？", "这个方法返回命名容器中已注册模块路由的只读快照，不包括未指定容器的父容器路由。每条记录有 Container、Target 和可空的 ServiceKey；读取时不会创建页面或区域。用它检查目标注册，用 Regions 检查挂载点，不要把服务键当作 Target。",
            """
            foreach (var route in _regions.GetRegisteredModuleRoutes()) {
                Console.WriteLine($"{route.Container} / {route.Target} / {route.ServiceKey}");
            }
            """),
        new("RegisterViewWithRegion：为区域预置内容（三种重载）", "适合让工具栏、提示面板等内容随区域加载。以下三种写法按需选一种。类型重载按具体类型无键解析，要求该类型已注册；无参工厂自行构造对象；带 provider 的工厂适合按接口或键解析。containerName 是实际容器名，省略时用父容器，找不到指定容器不会回退。若视图实现 IScaffoldDataContext，会使用该容器初始化它。",
            """
            _regions.RegisterViewWithRegion("Tools", typeof(ToolsPanel), "Common");
            _regions.RegisterViewWithRegion("Tools", () => new ToolsPanel(), "Common");
            _regions.RegisterViewWithRegion("Tools", provider =>
                provider.GetRequiredKeyedService<Control>("ToolsPanel"), "Common");
            """),
        new("预置与直接加入有何区别？", "RegisterViewWithRegion 在区域存在时立即装入，并保留工厂供同名区域重建时使用；区域不存在时先登记，等区域创建后执行。AddToRegion(name, view, containerName) 则接收已经创建的实例，要求区域此刻存在；同一实例已在区域内时，不再重复初始化。两者都不是按 Target 导航，不会创建路由或写导航历史。要明确显示已加入的视图，可以在区域上调用 Activate。",
            """
            var panel = new ToolsPanel();
            _regions.AddToRegion("Tools", panel, "Common");
            _regions.Regions["Tools"].Activate(panel);
            """),
        new("RequestNavigate：字符串、Uri 和对象参数", "前面的按钮使用字符串重载。已有 Uri 时可直接传 Uri；两种重载都可在回调后传 NavigationParameters。查询串适合文本，对象参数则能保留原类型；对象参数追加在查询参数之后，同名值不会互相覆盖。以下请求仍然只找一个 DocsReader 区域。",
            """
            var target = new Uri("RelayCommandDocs?section=examples", UriKind.Relative);
            var parameters = new NavigationParameters { { "pageNumber", 2 } };
            bool found = _regions.RequestNavigate("DocsReader", target, result => {
                Status = result.Error?.Message ?? (result.Result == true ? "已打开" : "导航未完成");
            }, parameters);
            """),
        new("RequestNavigateAsync：等待最终结果（两种重载）", "普通 RequestNavigate、创建区域和增添视图都应在 UI 线程上执行。如果调用方需要 await，或从后台发起请求，使用 RequestNavigateAsync：它将请求排入 UI 队列，再等到导航确认和结果返回，不会把页面构造移到后台。字符串和 Uri 两种重载都可选传 NavigationParameters。以下是两种等价写法，选用其一。",
            """
            var result = await _regions.RequestNavigateAsync("DocsReader", "RelayCommandDocs", parameters);

            var uri = new Uri("RelayCommandDocs", UriKind.Relative);
            var uriResult = await _regions.RequestNavigateAsync("DocsReader", uri, parameters);
            """),
        new("怎样判断导航结果？", "同步重载的 bool 只告诉你区域是否存在；需要判断页面是否打开，请读取回调或 await 得到的 NavigationResult。Result 为 true 表示成功；Error 有值时应查看实际异常；Result 为 false 且没有异常可表示导航被取消，例如当前页面拒绝离开。Context 保存本次请求的导航上下文。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
