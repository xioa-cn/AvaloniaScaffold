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
[Description("带键服务：注册键和注入键如何对应")]
[PageRouter<Control, DiDocsPage>(Target = "KeyedServicesDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DiDocsDiKeyedServicesViewModel))]
public partial class DiDocsDiKeyedServicesViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsDiKeyedServicesViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DiDocsDiKeyedServicesViewModel() { }

    public string PageTitle => "依赖注入文档";
    public string Breadcrumb => "开发文档  /  容器注册";
    public string Title => "带键服务：注册键和注入键如何对应";
    public string Summary => "同一个接口有两个实现时，先确定从哪个容器取，再用服务类型和键选中实现。下面让一个文档读取器同时使用本地源和远程源：构造参数取 local，字段取 remote。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("注册端：一个接口，两个键", "两项注册都公开为 IDocumentSource，只有 ServiceKeyed 不同。把键定义成常量，让注册端和使用方引用同一份拼写。示例使用 Microsoft.Extensions.DependencyInjection、Scaffold.DiProvider.Attributes、Scaffold.DiProvider.Gen 和 Scaffold.DependencyInjection.Attributes 命名空间。",
            """
            public interface IDocumentSource { string Name { get; } }

            public static class SourceKeys {
                public const string Local = "local";
                public const string Remote = "remote";
            }

            [Service]
            public class LocalSource : IDocumentSource {
                [ScaffoldConstructor(ServiceType = typeof(IDocumentSource), ServiceKeyed = SourceKeys.Local)]
                public LocalSource() { }
                public string Name => "本地";
            }

            [Service]
            public class RemoteSource : IDocumentSource {
                [ScaffoldConstructor(ServiceType = typeof(IDocumentSource), ServiceKeyed = SourceKeys.Remote)]
                public RemoteSource() { }
                public string Name => "远程";
            }
            """),
        new("使用端：在同一个读取器里对照", "[FromKeyedServices] 写在参数上：注册工厂从创建 DocumentReader 的容器取 local，将结果作为 primary 传入。[FromConstructorField] 只负责把实参存到 _primary。[InjectKey] 则写在 [Inject] 字段上，生成的构造函数从 [FromContainer] 指定的子容器取 remote。这里假设三个类都在 Docs 项目，子容器名为 Scaffold.Docs。",
            """
            [Service]
            public partial class DocumentReader {
                [FromConstructorField] private readonly IDocumentSource _primary;
                [Inject, FromContainer("Scaffold.Docs"), InjectKey(SourceKeys.Remote)]
                private readonly IDocumentSource _fallback;

                [ScaffoldConstructor, InjectionConstructor]
                public partial DocumentReader([FromKeyedServices(SourceKeys.Local)] IDocumentSource primary);

                public string Describe() => $"主源：{_primary.Name}；备用源：{_fallback?.Name ?? "未注册"}";
            }
            """),
        new("验证：读取器本身不需要键", "确保 DocsModule.RegisterTypes 已调用 services.AddDocsModule()。在模块的 OnInitialized 中执行下面两行，输出应为“主源：本地；备用源：远程”。DocumentReader 是无键注册；给它的依赖标键，不会让读取器自身变成带键服务。",
            """
            var reader = containerProvider.GetRequiredService<DocumentReader>();
            Console.WriteLine(reader.Describe());
            """),
        new("把键写错会怎样？", "如果 local 拼错，构造参数使用的 GetRequiredKeyedService 会在创建读取器时抛出异常。如果指定容器存在但 remote 拼错，字段使用的 GetKeyedService 返回 null，示例会显示“备用源：未注册”。两种情况都不会退回到另一个实现。排查时依次核对容器名、注册的接口类型和键；不要把 Scaffold.Docs 这个容器名当作服务键。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
