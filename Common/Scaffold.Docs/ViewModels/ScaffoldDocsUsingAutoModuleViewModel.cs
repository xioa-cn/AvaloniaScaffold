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
[Description("UsingAutoModule 特性文档")]
[PageRouter<Control, DiDocsPage>(Target = "UsingAutoModuleDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ScaffoldDocsUsingAutoModuleViewModel))]
public partial class ScaffoldDocsUsingAutoModuleViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ScaffoldDocsUsingAutoModuleViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ScaffoldDocsUsingAutoModuleViewModel() { }

    public string PageTitle => "模块开发文档";
    public string Breadcrumb => "开发文档  /  模块注册";
    public string Title => "用 [UsingAutoModule] 让宿主发现模块";
    public string Summary => "[UsingAutoModule] 写在宿主，而不是每个业务模块上。生成器在编译时把可见的模块整理成按名称查找的表，不会在运行时扫描目录中的 DLL。出现在表里只代表可以找到；是否启用，由 module.config 决定。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("让模块对宿主可见", "仅把项目放进解决方案不够。以接入 Scaffold.Docs 为例，在启动项目的 .csproj 中引用模块项目，并确认宿主已将 Scaffold.DiProvider.Gen 作为 Analyzer 引用。模块侧则应有可从宿主访问的 ScaffoldModule 子类，使用 [ModuleName] 声明名称、用 [SingletonModule] 生成 Instance。",
            """
            <ItemGroup>
              <ProjectReference Include="../Common/Scaffold.Docs/Scaffold.Docs.csproj" />
            </ItemGroup>
            """, Language: "XML"),
        new("在宿主声明唯一入口", "在现有 Program 类上标记一次即可，不要求 partial。生成器在入口类所在的命名空间生成 ModuleCollection，其中 AddLocatorModules 将模块名称映射到模块实例；例如引用文档模块后，键 Scaffold.Docs 对应 DocsModule.Instance。不要再手写同名 ModuleCollection。",
            """
            using Scaffold.DiProvider.Attributes;

            [UsingAutoModule]
            public static class Program {
                // 保留现有 Main 及启动代码。
            }
            """),
        new("在启动链中使用定位表", "这是宿主现有启动链的模块相关部分。AddProjectModule 接收生成的定位方法；AddUsingModule 读取配置，BuildUsingModules 从可定位模块中选出配置项，UseModule 再执行模块启动流程。",
            """
            .AddProjectModule(ModuleCollection.AddLocatorModules)
            .AddUsingModule()
            .AddSharedService()
            .BuildServiceProviderAndOpenChild()
            .BuildUsingModules()
            .UseModule()
            """),
        new("已发现，但模块没有启动？", "检查运行目录中的 module.config。要启用文档模块，可在已有 ScaffoldModules 根节点内追加下列条目，不要替换其他模块。Module 的 Name 对应 [ModuleName]；Container 的 Name 是子容器名，这里与 Docs 页面路由使用的 ContainerName 保持一致。",
            """
            <Container Name="Scaffold.Docs">
              <Module Name="Scaffold.Docs" />
            </Container>
            """, Language: "XML"),
        new("定位表没有生成？", "先确认宿主启用了生成器。SDI007 表示同一项目标记了多个入口；SDI008 表示模块不符合注册条件，请按诊断检查基类、特性或 Instance 的可访问性；SDI009 表示模块名称重复；SDI010 表示入口命名空间已有 ModuleCollection 类型。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
