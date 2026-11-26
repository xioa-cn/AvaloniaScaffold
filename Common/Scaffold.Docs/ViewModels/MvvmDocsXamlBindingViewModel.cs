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
[Description("XAML 数据绑定：显示、编辑与排错")]
[PageRouter<Control, DiDocsPage>(Target = "XamlBindingDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsXamlBindingViewModel))]
public partial class MvvmDocsXamlBindingViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsXamlBindingViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsXamlBindingViewModel() { }

    public string PageTitle => "MVVM 文档";
    public string Breadcrumb => "开发文档  /  MVVM  /  XAML 数据绑定";
    public string Title => "XAML 数据绑定：显示、编辑与排错";
    public string Summary => "看到 {Binding Title}，先问两个问题：这个控件正在读取哪个对象？值只从 VM 流向控件，还是也需要从控件写回 VM？用当前文档页和一个标题编辑器分别看这两个问题。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("DataContext 是实例，x:DataType 是类型", "没有指定其他来源时，Binding 从控件当前的 DataContext 读取属性。子控件通常继承上层的 DataContext。本项目的多个文章 VM 共用 DiDocsPage：导航把本次文章 VM 设为页面上下文，XAML 则声明它们共有的 IDocsArticle 接口。x:DataType 不会创建 VM，也不会为页面赋值；不要为了让绑定生效就在共享页面构造函数里 new 一个固定 VM。"),
        new("同一页里，Title 和 Heading 为什么都能绑定？", "下面摘出 DIDocsPage.axaml 的绑定结构。根节点按 IDocsArticle 检查 Title 和 Sections。ItemsControl 每生成一行，就把该行的数据上下文设为一个 DocsSection，所以模板要声明章节类型，并读 Heading。若在模板里写 Title，编译器会去 DocsSection 找，而不是去文章 VM 找。",
            """
            <UserControl xmlns="https://github.com/avaloniaui"
                         xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                         xmlns:docs="using:Scaffold.Modules.Scaffold.Docs.ViewModels"
                         x:DataType="docs:IDocsArticle" x:CompileBindings="True">
                <StackPanel>
                    <TextBlock Text="{Binding Title, Mode=OneWay}" />
                    <ItemsControl ItemsSource="{Binding Sections}">
                        <ItemsControl.ItemTemplate>
                            <DataTemplate x:DataType="docs:DocsSection">
                                <TextBlock Text="{Binding Heading}" />
                            </DataTemplate>
                        </ItemsControl.ItemTemplate>
                    </ItemsControl>
                </StackPanel>
            </UserControl>
            """, "XML"),
        new("编译绑定能检查什么？", "此页显式设置 x:CompileBindings=\"True\"，因此范围内的 {Binding ...} 会在构建时按声明类型检查路径。把 Title 写成 Ttile，或绑定某个具体 VM 才有、但 IDocsArticle 未声明的属性，都应该先修正路径或类型。单条路径也可显式写 {CompiledBinding Title}。{ReflectionBinding Title} 会把查找推迟到运行时，不会修复空的 DataContext 或错误的模板层级。"),
        new("OneWay 与 TwoWay：用同一个属性验证两个方向", "下面是独立示例，不修改只读的文章标题。把编辑器的 DataContext 设为同一个 TitleEditorViewModel 实例。TextBox 用 TwoWay：既读初始标题，也把输入写回公开 setter。TextBlock 用 OneWay：只显示标题。SetProperty 发出的属性通知让预览跟着输入变化。TwoWay 负责回写，但不替 VM 发通知。不显式指定 Mode 时由目标属性的默认模式决定。",
            """
            using Scaffold.Mvvm.Mvvm;

            namespace Demo.ViewModels;

            public sealed class TitleEditorViewModel : ViewModelBase {
                private string? _draftTitle = "订单列表";
                public string? DraftTitle {
                    get => _draftTitle;
                    set => SetProperty(ref _draftTitle, value);
                }
            }
            """),
        new("试一次：把“订单列表”改成“订单详情”", "把下面片段放在编辑器页面内。开始时两处都显示“订单列表”；输入新标题后，setter 应收到新值，预览应显示“订单详情”。若把输入框改为 OneWay，用户仍可编辑框里的文字，但输入不会经这条绑定写回 VM。",
            """
            <StackPanel xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                        xmlns:vm="using:Demo.ViewModels"
                        x:DataType="vm:TitleEditorViewModel" x:CompileBindings="True">
                <StackPanel.DataContext>
                    <vm:TitleEditorViewModel />
                </StackPanel.DataContext>
                <TextBox Text="{Binding DraftTitle, Mode=TwoWay}" />
                <TextBlock Text="{Binding DraftTitle, Mode=OneWay}" />
            </StackPanel>
            """, "XML"),
        new("编译时找不到绑定属性", "从报错的 AXAML 行开始，看错误中写的是哪个类型。如果是 DocsSection，就检查当前行模板的 x:DataType；如果是 IDocsArticle，就检查接口是否声明该属性。再核对大小写和公开 getter。不要先改为反射绑定来隐藏编译错误。"),
        new("运行后控件内容为空", "在绑定出错的控件上检查实际 DataContext，而不是只看页面根节点。可在 Avalonia 开发工具中查看该控件，或在调试器中观察 DataContext 的类型及属性值；在调试输出中查找 Binding 错误。若共享页拿到错误文章，检查路由的 ViewModelKey；若只有行内容空白，检查模板项和局部 DataContext 是否覆盖了继承值。"),
        new("界面不刷新或输入未写回", "先在 DraftTitle 的 setter 设置断点。输入时断点没命中：确认 TextBox 的绑定模式是 TwoWay，路径指向可写属性，且正在观察同一个 VM 实例。如果 setter 收到新值而预览不动：确认修改通过 SetProperty 或 ObservableProperty 生成的属性，而不是直接改后备字段；再检查预览绑定的属性名。若预览读的是另一个派生属性，还需要通知那个属性发生变化。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
