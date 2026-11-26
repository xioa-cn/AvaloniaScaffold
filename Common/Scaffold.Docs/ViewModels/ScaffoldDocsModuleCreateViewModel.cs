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
[Description("模块创建指南")]
[PageRouter<Control, DiDocsPage>(Target = "ModuleCreateDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsModuleCreateViewModel))]
public partial class ScaffoldDocsModuleCreateViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsModuleCreateViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsModuleCreateViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块创建";
    public string Title => "创建第一个业务模块";
    public string Summary => "以 Inventory 为例，在 Project/Inventory 下创建 Inventory.csproj 和入口类 InventoryModule。下面两种方式任选一种，不要在同一目录重复执行。所有命令均从含 AvaloniaScaffold.slnx 的解决方案根目录运行。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("方式一 · 启动创建向导", "使用 .NET 10 SDK 运行下列命令。依次输入模块名 Inventory、项目目录 Project/Inventory（可回车）、模块类名 InventoryModule。选择 y 可加入解决方案文件夹，分组名回车使用 Scaffold.Module；选择 n 则只生成文件。项目目录必须为空或尚不存在，不要只填已有的 Project。\n\ndotnet run --project Common/Scaffold.ModuleCreate/Scaffold.ModuleCreate.csproj"),
        new("方式一 · 一条命令完成同样的创建", "向导适合首次使用，下面的等价命令适合重复创建。参数顺序是目标目录、模块名、模块类名。省略类名时使用去掉点号的模块名；省略 --solution-folder 时不会修改解决方案。解决方案分组不改变磁盘路径。\n\ndotnet run --project Common/Scaffold.ModuleCreate/Scaffold.ModuleCreate.csproj -- Project/Inventory Inventory InventoryModule --solution-folder Scaffold.Module"),
        new("检查生成结果", "打开 Project/Inventory：Inventory.csproj 已引用基础容器、MVVM、DI 特性和代码生成器；InventoryModule.cs 是生命周期入口，InventoryModule.Icon.cs 提供导航图标。Locales 下有中英文 JSON，DependencyGraph.md 在构建时更新。使用工具创建的读者可直接跳到最后的构建与接入步骤。"),
        new("方式二 · 新建类库并配置引用", "运行 dotnet new classlib -n Inventory -o Project/Inventory -f net10.0。保留项目的 Nullable 与 ImplicitUsings 设置，在 Inventory.csproj 的 Project 节点内加入下列 ItemGroup。相对路径从 csproj 所在目录算起；前三项是普通项目引用，后三个生成器必须作为 Analyzer 引用。",
            "<ItemGroup>\n" +
            "  <ProjectReference Include=\"../../Common/Scaffold.DependencyInjection/Scaffold.DependencyInjection.csproj\" />\n" +
            "  <ProjectReference Include=\"../../Common/Scaffold.Mvvm/Scaffold.Mvvm.csproj\" />\n" +
            "  <ProjectReference Include=\"../../Gen/Scaffold.DiProvider.Attributes/Scaffold.DiProvider.Attributes.csproj\" />\n" +
            "  <ProjectReference Include=\"../../Gen/Scaffold.DiProvider.Gen/Scaffold.DiProvider.Gen.csproj\" OutputItemType=\"Analyzer\" ReferenceOutputAssembly=\"false\" />\n" +
            "  <ProjectReference Include=\"../../Gen/Scaffold.Lang.Gen/Scaffold.Lang.Gen.csproj\" OutputItemType=\"Analyzer\" ReferenceOutputAssembly=\"false\" />\n" +
            "  <ProjectReference Include=\"../../Gen/Scaffold.Authorization.Gen/Scaffold.Authorization.Gen.csproj\" OutputItemType=\"Analyzer\" ReferenceOutputAssembly=\"false\" />\n" +
            "  <CompilerVisibleProperty Include=\"MSBuildProjectDirectory\" />\n  <AdditionalFiles Include=\"Locales/*.json\" />\n</ItemGroup>", Language: "XML"),
        new("方式二 · 准备资源与模块入口", "先在项目目录创建 DependencyGraph.md（可为空），以及 Locales/zh_cn.json 和 Locales/en_us.json。两个 JSON 的键要一致，例如分别写入 { \"Title\": \"库存\" } 和 { \"Title\": \"Inventory\" }。再新建 InventoryModule.cs：",
            """
            using Microsoft.Extensions.DependencyInjection;
            using Scaffold.Common.Package.Startup;
            using Scaffold.DependencyInjection.Attributes;
            using Scaffold.DiProvider.Attributes;
            using Scaffold.DiProvider.Gen;
            using Scaffold.Mvvm.Module;
            using Scaffold.Mvvm.Mvvm;
            using Scaffold.Mvvm.Navigation;

            namespace Scaffold.Modules.Inventory;

            [SingletonModule]
            [ModuleName("Inventory", GeneratorClassName = "InventoryModuleCfg")]
            [DependencyGraph(RelativePath = "./DependencyGraph.md")]
            [LanguageDetection(Source = "Locales", Instance = true, Generator = "InventoryModuleLang")]
            public partial class InventoryModule : ScaffoldModule {
                public override void StartupCommand(StartupCommand? command = null) { }
                public override void RegisterTypes(IServiceCollection services) => services.AddInventoryModule();

                [RouterGen(typeof(INavigationService), InventoryModuleCfg.Module)]
                [RouteRegister(RegisterType = typeof(INavigationService), RegisterMethod = "RegisterInventoryRoutes")]
                public override void OnInitialized(IServiceProvider provider) {
                    _ = InventoryModuleLang.Instance;
                    provider.GetRequiredService<INavigationService>().RegisterInventoryRoutes();
                }

                public override void OnShutdown() { }
            }
            """),
        new("方式二 · 添加导航图标", "新建 InventoryModule.Icon.cs，保持与主文件相同的命名空间和部分类名。只处理本模块认识的导航键；其他键返回 null。",
            """
            using Avalonia.Media;
            using Scaffold.Mvvm.Desktops;

            namespace Scaffold.Modules.Inventory;

            public partial class InventoryModule : INavIcon {
                public Geometry? Icon(string navKeyed) => navKeyed == InventoryModuleCfg.Module
                    ? Geometry.Parse("M3,5 H9 L11,7 H21 V19 H3 Z") : null;
            }
            """),
        new("两种方式最后都要做什么？", "先运行 dotnet build Project/Inventory/Inventory.csproj。如果还没加入解决方案，可运行 dotnet sln AvaloniaScaffold.slnx add Project/Inventory/Inventory.csproj --solution-folder Scaffold.Module。\n\n加入解决方案只是方便开发，不代表应用会加载模块。要在当前宿主中运行，请参照 Scaffold.Docs，在 Scaffold.ConnectionLayer 中引用 Inventory.csproj，并在宿主使用的 module.config 的 ScaffoldModules 节点内添加下列容器配置，保留已有容器。重新构建并启动宿主。",
            "<Container Name=\"Inventory\">\n  <Module Name=\"Inventory\" />\n</Container>", Language: "XML")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}