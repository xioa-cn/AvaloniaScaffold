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
[Description("ViewModelBase 与属性通知")]
[PageRouter<Control, DiDocsPage>(Target = "ViewModelBaseDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsViewModelBaseViewModel))]
public partial class MvvmDocsViewModelBaseViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsViewModelBaseViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsViewModelBaseViewModel() { }

    public string PageTitle => "MVVM 开发文档";
    public string Breadcrumb => "开发文档  /  属性绑定";
    public string Title => "ViewModelBase 与属性通知";
    public string Summary => "页面第一次能显示标题，为什么改了标题却不刷新？绑定第一次会读取属性；之后要靠 PropertyChanged 知道何时重读。ViewModelBase 提供了发通知的能力，但不会替普通 setter 发通知。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("基类提供什么？", "Scaffold 的 ViewModelBase 是继承 CommunityToolkit.Mvvm 的 ObservableObject 的抽象类，没有额外的属性拦截逻辑。子类可以使用 PropertyChanged、SetProperty 和 OnPropertyChanged。下面的普通属性可以显示初值，但从 VM 再给 Title 赋值时，已绑定的文本不会因此收到更新通知。只读且不会变化的值则不需要通知。",
            """
            public class EditorViewModel : ViewModelBase {
                public string Title { get; set; } = "草稿";
            }
            """),
        new("写法一：自动通知，并声明谁依赖它", "将类和被标记的属性都声明为 partial。[ObservableProperty] 生成比较旧值、保存新值和通知 Title 的 setter。Caption 是计算属性，没有自己的 setter；绑定引擎不会分析它的 getter 来推断依赖，因此用 [NotifyPropertyChangedFor] 在 Title 改变时也通知 Caption。",
            """
            using CommunityToolkit.Mvvm.ComponentModel;
            using Scaffold.Mvvm.Mvvm;

            public partial class EditorViewModel : ViewModelBase {
                [ObservableProperty, NotifyPropertyChangedFor(nameof(Caption))]
                public partial string Title { get; set; } = "草稿";

                public string Caption => $"正在编辑：{Title}";
            }
            """),
        new("写法二：需要处理输入时手写 setter", "这是上一例的替代写法，不要同时声明两个 Title。这里先去掉首尾空白，再用 SetProperty 比较并更新字段。它已经负责通知 Title；只有值确实变化时，才额外通知 Caption。直接写 _title 会绕开这两项通知。",
            """
            public class EditorViewModel : ViewModelBase {
                private string _title = "草稿";

                public string Title {
                    get => _title;
                    set {
                        if (SetProperty(ref _title, value.Trim())) {
                            OnPropertyChanged(nameof(Caption));
                        }
                    }
                }

                public string Caption => $"正在编辑：{Title}";
            }
            """),
        new("用两个控件验证刷新", "让页面的 DataContext 指向同一个 EditorViewModel 实例。输入框双向绑定 Title，预览只读取 Caption。输入“周报”后，预览应显示“正在编辑：周报”。如果输入框能改、预览却停在“草稿”，先看 Title 是否通知了 Caption；TwoWay 只决定值的传递方向，不会替计算属性发通知。",
            """
            <StackPanel>
                <TextBox Text="{Binding Title, Mode=TwoWay}" />
                <TextBlock Text="{Binding Caption}" />
            </StackPanel>
            """, Language: "XML")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
