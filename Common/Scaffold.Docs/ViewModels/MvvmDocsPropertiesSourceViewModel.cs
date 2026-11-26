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
[Description("PropertiesSource 与 IProperties")]
[PageRouter<Control, DiDocsPage>(Target = "PropertiesSourceDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsPropertiesSourceViewModel))]
public partial class MvvmDocsPropertiesSourceViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsPropertiesSourceViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsPropertiesSourceViewModel() { }

    public string PageTitle => "MVVM 开发文档";
    public string Breadcrumb => "开发文档  /  页面绑定";
    public string Title => "[PropertiesSource] 与 IProperties：按名称读取属性";
    public string Summary => "如果已经知道类型，直接读取 vm.Draft 即可。只有在调用方拿到的是属性名时，才需要 IProperties。它提供 Properties(string propertyName) 方法；[PropertiesSource] 在编译时生成这个方法，不靠反射，也不负责 DI 注册或属性变更通知。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("自动生成：在 VM 上标记一次", "引用 Scaffold.DiProvider.Gen 作为 Analyzer，在 partial 类上标注 [PropertiesSource]；如果类是嵌套的，外层类型也要是 partial。生成器会显式实现 IProperties，不必手写接口方法。下面允许按名称读取 Draft，但不通过这个接口提供 ScratchText。",
            """
            using Scaffold.DiProvider.Attributes;

            public record DraftModel(string Title);

            [PropertiesSource]
            public partial class WorkspaceViewModel {
                public DraftModel Draft { get; } = new("未命名草稿");

                [ExcludedPropertySource]
                public string ScratchText { get; set; } = "";
            }
            """),
        new("读取：返回属性当前的值，而不是属性描述", "用接口调用显式实现。名称区分大小写，建议传 nameof，避免重命名后遗漏字符串。返回类型为 object?，可用模式匹配取回具体类型。示例中只有第一次查找返回 DraftModel；未命中、被排除和属性值本身为 null，单看返回值无法区分。",
            """
            IProperties source = new WorkspaceViewModel();
            if (source.Properties(nameof(WorkspaceViewModel.Draft)) is DraftModel draft) {
                Console.WriteLine(draft.Title);
            }
            var wrongCase = source.Properties("draft");
            var excluded = source.Properties(nameof(WorkspaceViewModel.ScratchText));
            """),
        new("哪些成员会被收录？", "生成器从当前类型向基类查找，按名称去重，派生类型同名成员优先。它收录 getter 对生成位置可访问的属性，包括只读属性、静态属性以及当前类自己的私有属性；不收录普通字段、索引器或显式接口属性。要排除某个可读属性，把 [ExcludedPropertySource] 标在该属性上。"),
        new("与 ScaffoldView.PropertyName 配合", "假设 WorkspaceViewModel 已在页面所属容器中无键注册。下面的声明先解析 VM，再调用其 IProperties.Properties(\"Draft\")，把返回的 DraftModel 设为页面的 DataContext。因此 XAML 绑定 Title，而不是 Draft.Title。省略 PropertyName 时绑定整个 VM，不要求实现 IProperties。这里不是路径表达式，不要写 Draft.Title；也不会自动追踪 Draft 被替换。",
            """
            [ScaffoldView<WorkspaceViewModel>(PropertyName = nameof(WorkspaceViewModel.Draft))]
            public partial class DraftPage : UserControl { }
            """),
        new("只想提供一个入口？手写 IProperties", "如果只希望公开明确选定的属性，可以用下面的类替代前面的 WorkspaceViewModel。它复用同一个 DraftModel，不需要 [PropertiesSource] 或 partial；页面仍通过同一接口读取 Draft。手写时，未知名称如何处理由实现决定，这里沿用生成器返回 null 的约定。",
            """
            public class WorkspaceViewModel : IProperties {
                public DraftModel Draft { get; } = new("未命名草稿");

                public object? Properties(string propertyName) => propertyName switch {
                    nameof(Draft) => Draft,
                    _ => null
                };
            }
            """)
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
