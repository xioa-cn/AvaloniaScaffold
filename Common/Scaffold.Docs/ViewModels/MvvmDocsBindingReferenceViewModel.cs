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
[Description("Avalonia 绑定类型、版本与 Native AOT")]
[PageRouter<Control, DiDocsPage>(Target = "BindingReferenceDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsBindingReferenceViewModel))]
public partial class MvvmDocsBindingReferenceViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsBindingReferenceViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsBindingReferenceViewModel() { }

    public string PageTitle => "MVVM 文档";
    public string Breadcrumb => "开发文档  /  MVVM  /  绑定参考";
    public string Title => "Avalonia 绑定类型、版本与 Native AOT";
    public string Summary => "以本项目还原的 Avalonia 12.1.6 为准，列出核心框架面向页面作者的 XAML 数据绑定，并区分同名 C# API。版本列说明哪个稳定版本已经支持该写法；“至少”是已核对的历史下限，不代表首次发布。AOT 列判断的是绑定路径，不是对整个应用或第三方转换器的保证。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("绑定类型速查", "需要发布 Native AOT 时，优先让编译器看得到属性路径。普通 Binding 要先看编译设置；MultiBinding 要逐个看子绑定。历史版本列说明功能可用，不表示早期 Avalonia 版本本身支持今天的 .NET Native AOT 发布。",
            """
            写法                         已核对的可用版本       12.1.6 的 Native AOT 判断
            {Binding}                    至少 0.7.0            编译路径支持；反射路径不保证
            {CompiledBinding}            0.10.0 已支持         支持，使用已知源类型
            {ReflectionBinding}          0.10.0 已支持         不保证，依赖保留运行时成员
            <MultiBinding>               至少 0.7.0            取决于每个子绑定及转换器
            {TemplateBinding}            至少 0.7.0            支持，直接引用模板父控件属性
            C# CompiledBinding.Create    12.0.0 已支持         支持静态可分析的属性表达式
            C# new ReflectionBinding     12.0.0 已支持         与反射路径相同，不保证
            C# new Binding               至少 0.7.0            12.x 为反射兼容入口，不保证
            """, "Text"),
        new("Binding：同一行 XAML 可以走两条路径", "12.1.6 包的默认项目设置开启编译绑定，但项目可以覆盖它，局部 x:CompileBindings 也可以改变策略。本项目的 DIDocsPage.axaml 同时声明 x:DataType 和 x:CompileBindings=True。因此下面两行都会按 IDocsArticle 的 Title 编译。若关闭编译，同样的普通 Binding 将按字符串查找，不会因为声明了 x:DataType 就自动变成 AOT 安全。",
            """
            <StackPanel xmlns:docs="using:Scaffold.Modules.Scaffold.Docs.ViewModels"
                        x:DataType="docs:IDocsArticle" x:CompileBindings="True">
                <TextBlock Text="{Binding Title}" />
                <TextBlock Text="{CompiledBinding Title}" />
            </StackPanel>
            """, "XML"),
        new("CompiledBinding 与 ReflectionBinding：显式选择", "CompiledBinding 让 XAML 编译器验证路径，适合普通 VM 和强类型模板。ReflectionBinding 则显式要求在运行时查找，即使外层开启编译绑定也是如此。Native AOT 并非禁止一切反射，但裁剪器无法单凭字符串保证保留属性访问器。开发版正常、发布后读不到值时，优先改为强类型绑定；确实需要反射时，要显式保留所需成员并在发布产物中测试读和写。",
            """
            <TextBlock Text="{CompiledBinding Title}" />
            <TextBlock Text="{ReflectionBinding Title}" />
            """, "XML"),
        new("MultiBinding：检查每一个输入", "需要把多项值组合成一个输出时使用。下面取文章的 Title 和 Summary，用 StringFormat 合并，不需要自定义转换器。每条路径都显式编译；若改用 IMultiValueConverter，还需检查其实现是否依赖未保留的反射成员。不要把 MultiBinding 理解成将编辑结果自动拆回多个属性的 TwoWay 绑定。",
            """
            <TextBlock x:DataType="docs:IDocsArticle">
                <TextBlock.Text>
                    <MultiBinding StringFormat="{}{0}：{1}">
                        <CompiledBinding Path="Title" />
                        <CompiledBinding Path="Summary" />
                    </MultiBinding>
                </TextBlock.Text>
            </TextBlock>
            """, "XML"),
        new("TemplateBinding：读取应用模板的控件", "在 ControlTemplate 中，下面的 Background 来自使用该模板的 Button，而不是页面 VM。绑定的是一个已注册的 AvaloniaProperty，不需要通过字符串在 DataContext 上查找成员。它不是任意多段路径的缩写；要绑定 VM 的属性，请使用数据绑定而不是 TemplateBinding。",
            """
            <ControlTemplate TargetType="Button">
                <Border Background="{TemplateBinding Background}" />
            </ControlTemplate>
            """, "XML"),
        new("C#：不要把 new Binding 当成编译绑定", "x:CompileBindings 只控制 XAML，不会重写 C# 代码。12.x 的 Avalonia.Data.Binding 保留了部分 11.x 兼容性。想在 C# 使用强类型路径，可以用 12.0.0 已提供的 CompiledBinding.Create；需要运行时路径时用 ReflectionBinding。即使用 nameof 拼出字符串，后者仍然是反射访问。",
            """
            var typed = Avalonia.Data.CompiledBinding.Create<IDocsArticle, string>(article => article.Title);
            titleBlock.Bind(TextBlock.TextProperty, typed);

            var dynamicPath = new Avalonia.Data.ReflectionBinding(nameof(IDocsArticle.Title));
            otherBlock.Bind(TextBlock.TextProperty, dynamicPath);
            """),
        new("哪些名字不是另一种数据绑定", "Default、OneTime、OneWay、TwoWay、OneWayToSource 是 BindingMode，控制数据流向，不决定是否使用反射。ElementName、RelativeSource、Source、#控件名和 $parent 选择来源；Converter、StringFormat 改变值的表示。StaticResource 和 DynamicResource 查找资源，KeyBinding 将按键手势映射到命令，都不是这里的 VM 属性绑定。C# 也可用 Bind 把 IObservable 的值送到属性，这不是一种 XAML 路径语法。不要从 WPF 或 WinUI 的名称推断 Avalonia 提供 PriorityBinding 或 x:Bind。"),
        new("如何核对版本与发布结果", "历史依据是 AvaloniaUI/Avalonia 官方仓库的稳定标签：0.7.0 的 src/Markup/Avalonia.Markup/Data 已有 Binding、MultiBinding 和 TemplateBinding；0.10.0 的 Avalonia.Markup.Xaml/MarkupExtensions 已有 CompiledBindingExtension 和 ReflectionBindingExtension。C# API 对照了官方 11.0.0、12.0.0 和 12.1.6 包，12.x 的实现见 src/Avalonia.Base/Data。普通构建只能验证文档项目，不等于验证 Native AOT。发布检查应对实际宿主和目标 RID 启用 PublishAot，检查裁剪与 AOT 警告，再运行发布产物测试读取、通知刷新和双向回写。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
