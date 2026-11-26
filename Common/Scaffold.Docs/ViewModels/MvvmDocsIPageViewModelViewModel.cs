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
[Description("IPageViewModel：由 ViewModel 指定页面")]
[PageRouter<Control, DiDocsPage>(Target = "IPageViewModelDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsIPageViewModelViewModel))]
public partial class MvvmDocsIPageViewModelViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsIPageViewModelViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsIPageViewModelViewModel() { }

    public string PageTitle => "MVVM 开发文档";
    public string Breadcrumb => "开发文档  /  页面绑定";
    public string Title => "IPageViewModel<TPage>：由 ViewModel 指定页面";
    public string Summary => "ModulePage 固定搭配 ModulePageViewModel，所以由页面选 VM。文档模块恰好相反：每篇文章有自己的 VM，却使用同一种 DiDocsPage。导航先选文章，再把页面交给这篇文章的 VM。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("谁设置 DataContext？", "接口中的 T 是页面类型，不是 VM 类型。BindingPage 指向当前绑定的页面实例。下面是 IPageViewModel 的默认实现：Initialize 把 VM 自身设为页面的 DataContext。它不负责查找或创建页面；如果还没有绑定页面，直接调用默认 Initialize 不会产生任何效果。",
            """
            public interface IPageViewModel<out T> where T : Control {
                T? BindingPage { get; }

                void Initialize() {
                    this.BindingPage?.DataContext = this;
                }
            }
            """),
        new("打开一篇文章时的顺序", "以本文为例，路由生成器已给 partial VM 补上 IPageViewModel<DiDocsPage> 和接收页面的 BindPage 实现，不必再手写 BindingPage。首次创建该路由的内容时，导航先从模块容器解析本文 VM，再从同一容器取得 DiDocsPage，调用 BindPage 记录这个实例，最后调用 VM 的 Initialize。此分支随后直接返回页面，不再调用 IScaffoldDataContext.SetDataContext 去解析第二个 VM。"),
        new("两篇文章，一份 XAML", "打开 ScaffoldViewDocs 时，DataContext 是 MvvmDocsScaffoldViewViewModel；打开 PropertiesSourceDocs 时，则是 MvvmDocsPropertiesSourceViewModel。两个 VM 都实现 IDocsArticle，各自提供 Title 和 Sections。DiDocsPage 的根控件声明 x:DataType 为 docs:IDocsArticle，下面两个绑定就能显示任一篇文章。x:DataType 约束编译绑定的类型，不负责创建或设置 DataContext。",
            """
            <TextBlock Text="{Binding Title}" />
            <ItemsControl ItemsSource="{Binding Sections}" />
            """, Language: "XML"),
        new("共用页面类型，不是争用一个控件实例", "DiDocsPage 在 Docs 容器中按 Transient 注册。不同文章可以分别持有同一种布局的页面实例，各自绑定自己的 VM；不应把页面改成 Singleton，再靠切换同一个控件的 DataContext 来区分文章。要新增同布局的文章，提供新的文章 VM 即可，不用复制 XAML 或在页面构造函数里按文章名分支。"),
        new("与 ScaffoldView、PropertyName 的区别", "页面主导时，ScaffoldView 先解析页面指定的 VM；如果设置了 PropertyName，再通过 IProperties 取出一个属性值作为 DataContext。VM 主导时，路由已经选定 VM，默认直接绑定该 VM，不需要 PropertiesSource 或 PropertyName。选哪种方式，看谁决定内容：页面固定用哪个 VM，还是多个内容 VM 选择同一种页面。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
