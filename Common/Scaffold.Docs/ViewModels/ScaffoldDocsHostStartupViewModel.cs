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
[Description("宿主启动顺序文档")]
[PageRouter<Control, DiDocsPage>(Target = "HostStartupDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsHostStartupViewModel))]
public partial class ScaffoldDocsHostStartupViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsHostStartupViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsHostStartupViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块启动";
    public string Title => "宿主怎样把配置变成运行中的模块";
    public string Summary => "以 ScaffoldStartup.Program 为例。先分别回答“有哪些可用模块”和“本次配置要哪些模块”，再构建父容器，最后匹配两份名单、创建子容器并启动模块。定位到实例、选中模块、完成初始化，是三个不同的时间点。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("先看完整顺序", "以下是 Program.Main 中与模块有关的连续六步。前三步操作宿主的 IServiceCollection：此时登记的是服务，还没有父容器。第四步构建并返回父 IServiceProvider；后两步使用它，返回的也仍是父容器。UseModule 完成后，宿主才继续配置桌面入口和 Avalonia。",
            """
            .AddProjectModule(ModuleCollection.AddLocatorModules)
            .AddUsingModule()
            .AddSharedService()
            .BuildServiceProviderAndOpenChild()
            .BuildUsingModules()
            .UseModule()
            """),
        new("1 · AddProjectModule：建立候选模块表", "宿主创建 ProjectModule，立即执行传入的 AddLocatorModules，再将这个 ProjectModule 登记为父容器单例。[UsingAutoModule] 生成的回调以 [ModuleName] 为键、模块的静态 Instance 为值建立定位表。读取 Instance 可以触发模块静态构造函数，所以模块能在这里登记共享服务。这一步不读 module.config，也不会为候选模块创建子容器；不传定位回调，就没有这份候选名单。"),
        new("2 · AddUsingModule：读取启动配置", "默认立即打开 AppContext.BaseDirectory 下的 module.config，也可传入文件路径。它校验 XML，并把每一项保存为“容器名 → 模块名”，以 UsingModuleKeys 单例登记到宿主服务集合。容器名重复或文件读不到，会在这里报错。它不查候选表，所以 XML 格式正确不代表模块名一定存在。"),
        new("3 · AddSharedService：封存共享注册", "这一步将 SharedServiceCollection 之前登记的共享单例描述加入父服务集合，并封存登记表；不是在此时逐一调用服务工厂。把它放在定位模块之后，静态构造函数才来得及登记；放在构建父容器之前，父容器才能包含这些描述。封存后再 Register 会失败。RegisterChild 登记的子容器本地服务并不会因此变成父容器单例。"),
        new("4 · BuildServiceProviderAndOpenChild：构建父容器", "宿主用前三步准备好的服务集合构建父 IServiceProvider，把它保存到 ScaffoldDiCollection，同时准备按名称保存子容器的表。OpenChild 表示可以开始登记子容器，不是已经创建了子容器。此时可以从父容器解析 ProjectModule 和 UsingModuleKeys，但还不能按配置中的容器名取模块服务。"),
        new("5 · BuildUsingModules：按名称取交集", "从父容器获取 ProjectModule 和 UsingModuleKeys，按区分大小写的模块名筛选候选表，把匹配结果写入 ProjectModule.UsingModules。参与筛选的是内层 Module.Name，不是外层 Container.Name。未配置的候选模块不会被选中；配置中拼错的名字也不会凭空生成实例。此时只得到选中名单，仍未创建子容器，也未调用模块初始化。"),
        new("6 · UseModule：校验映射并启动", "先确认收到的正是第四步构建的父容器，且已经执行过第五步。宿主随后按配置顺序逐项将容器名匹配到选中的模块；若有一项找不到，就在调用模块回调之前报出对应的容器名和模块名。校验通过后，宿主先向所有配置项传递启动参数，再收集各自的服务注册，随后构建全部命名子容器，最后才逐个把对应的子容器交给模块初始化。因此初始化时其他子容器已经存在，但其他模块的初始化逻辑不一定已完成。"),
        new("按失败位置排查：配置里写了一个不存在的模块", "假设下面是 module.config 中的一个 Container 节点，而候选表里只有 Scaffold.Docs。第二步会接受这段结构正确的 XML；第五步不会选中不存在的 Scaffold.Doc；第六步才会提示 DocsUI 对应的模块未找到或未启用。应改正内层 Module.Name 或补上宿主对模块的引用，而不是改外层容器名。",
            """
            <Container Name="DocsUI">
                <Module Name="Scaffold.Doc" />
            </Container>
            """, Language: "XML")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
