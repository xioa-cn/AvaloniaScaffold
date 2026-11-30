using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

public abstract class AvaloniaBasicsArticle : ViewModelBase, IDocsArticle, INavigationAware {
    public string PageTitle => "Avalonia 基础文档";
    public string Breadcrumb => $"开发文档  /  Avalonia 基础  /  {Title}";
    public abstract string Title { get; }
    public abstract string Summary { get; }
    public abstract IReadOnlyList<DocsSection> Sections { get; }
    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}

[Service, Description("编写 Style")]
[PageRouter<Control, DiDocsPage>(Target = "BasicsStyleDocs", ContainerName = DocsModuleCfg.Module, ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(BasicsStyleDocsViewModel))]
public partial class BasicsStyleDocsViewModel : AvaloniaBasicsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(BasicsStyleDocsViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public BasicsStyleDocsViewModel() { }
    public override string Title => "编写 Style";
    public override string Summary => "先用 Selector 选中控件，再用 Setter 改属性。下面从可直接使用的按钮样式开始，按类型、名称、类、状态、属性、层级、位置和模板列出选择器写法，最后说明样式文件复用、C# 写法和优先级。";
    public override IReadOnlyList<DocsSection> Sections { get; } = [
        new("给保存按钮加一个样式类", "将样式放在页面的 UserControl.Styles 中，再把按钮放到页面内容里。Button.save 匹配带 save 类的按钮；Classes 写 save，不带点。普通按钮仍使用原主题。",
            """
            <UserControl.Styles>
                <Style Selector="Button.save">
                    <Setter Property="Padding" Value="16,8" />
                    <Setter Property="Background" Value="{DynamicResource ScaffoldPrimaryBrush}" />
                    <Setter Property="Foreground" Value="{DynamicResource ScaffoldOnPrimaryBrush}" />
                </Style>
            </UserControl.Styles>
            <Button Classes="save" Content="保存" />
            """, "XML"),
        new("按状态应用，不在事件中改颜色", "Button.save:pointerover 匹配悬停，Button.save:disabled 匹配禁用。业务状态可以绑定类：下面的 IsDirty 是页面 VM 的布尔属性，为 true 才匹配 TextBlock.pending。",
            """
            <UserControl.Styles>
                <Style Selector="TextBlock.pending">
                    <Setter Property="FontWeight" Value="Bold" />
                </Style>
            </UserControl.Styles>
            <TextBlock Classes.pending="{Binding IsDirty}" Text="编辑状态" />
            """, "XML"),
        new("选择器速查：类型、名称、类和命名空间", "左边是可填入 Selector 的表达式。Classes 在控件上用空格分隔；选择器用点连接表示同时满足。类型匹配看控件的 StyleKey，若要包括派生类型要明确用 :is。local 必须是当前 AXAML 已声明的命名空间前缀。",
            """
            Button                         按 Button 样式类型匹配
            :is(Button)                    包含 Button 及按派生类型匹配的控件
            local|ManagementTable          自定义类型；选择器里用 |，控件标签里用 :
            #SaveButton                    匹配 Name 或 x:Name 为 SaveButton 的元素
            Button#SaveButton              名称和类型同时满足
            .compact                       仅按类匹配；跨类型 Setter 要明确目标属性
            Button.compact                 按钮且带 compact 类
            Button.compact.primary         两个类都要有：Classes="compact primary"
            Button.compact, ToggleButton.compact    或匹配；只能设置两者都支持的属性
            Button:not(.compact)           排除带 compact 类的按钮
            """, "text"),
        new("选择器速查：伪类、属性和布尔条件", "伪类由控件维护，不是任意 VM 属性。属性选择器比较控件属性的值，不支持任意 C# 条件。业务计算放在 VM，用 Classes.xxx 绑定布尔结果；自定义控件也可以在内部用 PseudoClasses.Set 发布自己的状态。项目的 ManagementTable 就提供了 :empty。",
            """
            Button:pointerover                 指针悬停
            Button:pressed                     按钮被按下
            Button:disabled                    有效禁用状态（也可能来自父级）
            Button:focus-visible               应显示键盘焦点提示
            Border:focus-within                自身或内部元素具有焦点
            ToggleButton:checked               开关已选中
            ListBoxItem:selected               列表项已选中
            Button.save:focus:pointerover      类与两个状态同时满足
            Button[IsDefault=True]             普通属性等值比较
            TextBlock[(Grid.Row)=1]            附加属性名须加圆括号
            """, "text"),
        new("选择器速查：子代、后代、模板部件和序号", "空格和 > 在逻辑树上查找；跨进 ControlTemplate 才用 /template/。下面几个写法来自 ManagementTableStyles.axaml。列表行可能包在 ContentPresenter 或项容器里，因此要对实际容器而非数据对象计算位置。序号从 1 开始。",
            """
            Border.tableRow TextBlock                         行内任意深度的文字
            Border.tableRow > local|ManagementTableGrid       只选直接子元素
            local|ManagementTable:empty /template/ TextBlock#EmptyMessage
                                                              空表时选模板内的具名文字
            ContentPresenter:nth-child(odd)                   奇数项；even 表示偶数项
            ContentPresenter:nth-child(3n+1)                  第 1、4、7… 项
            ContentPresenter:nth-last-child(1) > Border.tableRow
                                                              最后一项内的行边框
            """, "text"),
        new("嵌套写法：用 ^ 复用外层选择器", "^ 代表外层完整选择器。^:pointerover 是同一行进入悬停；^ TextBlock 是行内部的文字。是否有空格会改变目标。下面的样式只影响 auditRow，不会修改全页文字。",
            """
            <Style Selector="Border.auditRow">
                <Setter Property="Padding" Value="8,4" />
                <Style Selector="^:pointerover">
                    <Setter Property="Background" Value="{DynamicResource ScaffoldSurfaceContainerLowBrush}" />
                </Style>
                <Style Selector="^ TextBlock">
                    <Setter Property="VerticalAlignment" Value="Center" />
                </Style>
            </Style>
            """, "XML"),
        new("Setter：常量、资源、绑定、对象和附加属性", "Value 可写字面量。StaticResource 用于已定义、只需查找一次的资源；DynamicResource 用于随主题切换的颜色。绑定读取被选中控件的 DataContext；下面用 ReflectionBinding 让独立样式无需声明 VM 类型，若使用 CompiledBinding 应提供正确的 x:DataType。布局附加属性要写拥有者，例如 Grid.Column。",
            """
            <Style Selector="TextBlock.reading">
                <Setter Property="Margin" Value="4,2" />
                <Setter Property="Grid.Column" Value="1" />
                <Setter Property="Foreground" Value="{DynamicResource ScaffoldOnSurfaceBrush}" />
                <Setter Property="Text" Value="{ReflectionBinding DisplayValue}" />
            </Style>
            <Style Selector="Border.notice">
                <Setter Property="Child">
                    <Template><TextBlock Text="尚无记录" /></Template>
                </Setter>
            </Style>
            """, "XML"),
        new("Setter 为什么有时要写 Template？", "一个 Setter 中直接创建的对象可能被所有匹配项共享。厚度等简单值可直接赋；如上例一样给多个 Border 创建 Child 时，要通过 Template 为每个匹配控件创建独立的子元素。不要把一个已有父控件的 TextBlock 实例重复用作 Child。"),
        new("作用域与独立文件：Styles 不等于 Resources", "只在一组控件内应用就放在 Grid.Styles 等容器上；整页放 UserControl.Styles 或 Window.Styles；全应用放 Application.Styles。多个页面共用时，把规则保存在根元素为 Styles 的文件中，再于目标作用域引入。下面是 AuthPage.axaml 的项目用法。跨程序集可用 avares://程序集名/路径。ResourceInclude 引入的是资源字典，不是选择器样式集合。",
            """
            <UserControl.Styles>
                <StyleInclude Source="/Windows/ManagementTableStyles.axaml" />
                <Style Selector="TextBlock.pageHint">
                    <Setter Property="Foreground" Value="{DynamicResource ScaffoldOnSurfaceVariantBrush}" />
                </Style>
            </UserControl.Styles>
            """, "XML"),
        new("复用：类组合，还是有键的 ControlTheme？", "希望紧凑、强调两种效果独立开关，就用 Classes=\"compact primary\"；Class 的书写顺序不决定覆盖顺序。普通 Style 靠选择器自动匹配，不写 WPF 的 Style.BasedOn。若要像命名方案一样明确选择或派生整套控件主题，才在 Resources 中声明带键的 ControlTheme，控件通过 Theme 来选。下面保留现有 Button 模板，仅覆盖按钮间距。",
            """
            <UserControl.Resources>
                <ControlTheme x:Key="CompactAction" TargetType="Button"
                              BasedOn="{StaticResource {x:Type Button}}">
                    <Setter Property="Padding" Value="8,2" />
                </ControlTheme>
            </UserControl.Resources>
            <Button Theme="{StaticResource CompactAction}" Content="刷新" />
            """, "XML"),
        new("响应式写法：按父容器宽度切换", "属性等值选择器不能表达 Width 小于某值。此时把祖先标记为容器，在 Styles 中使用 ContainerQuery；查询控制后代而不是被测量的容器本身。这里可用宽度降到 420 时隐藏辅助说明，页面主体仍保留。",
            """
            <UserControl.Styles>
                <ContainerQuery Name="editorArea" Query="max-width:420">
                    <Style Selector="TextBlock.detail"><Setter Property="IsVisible" Value="False" /></Style>
                </ContainerQuery>
            </UserControl.Styles>
            <Grid Container.Name="editorArea" Container.Sizing="Width">
                <TextBlock Classes="detail" Text="编辑后请保存" />
            </Grid>
            """, "XML"),
        new("在 C# 创建样式或切换类", "运行时生成界面时，Style 的选择器可以用 C# 构造。以下代码放在页面构造函数的 InitializeComponent() 之后，SaveButton 是页面已命名按钮。样式只添加一次；业务状态变化时切换类，而不是不断添加新 Style。",
            """
            var compact = new Style(selector => selector.OfType<Button>().Class("compact")) {
                Setters = { new Setter(Button.PaddingProperty, new Thickness(8, 2)) }
            };
            Styles.Add(compact);
            SaveButton.Classes.Add("compact");
            // 恢复：SaveButton.Classes.Remove("compact");
            """),
        new("冲突排查：选择器命中 ≠ 最终显示", "先在开发工具中确认目标元素、StyleKey、类、伪类和逻辑父级，再查看被覆盖的属性值。对同一 StyledProperty，通常按动画值、本地值、条件样式、模板值、普通样式、继承值的顺序取有效值。同等级再看作用域距离和声明先后，不按 CSS 的选择器分数判断。若按钮 Background 已变但画面没变，要检查实际绘制背景的是不是模板里的 ContentPresenter；只在确认部件名称和类型后用 /template/。需要随状态变化时优先使用伪类或类绑定，而非 WPF Trigger；需要控制时间曲线时参看第二章的 Transitions 和 Style.Animations。")
    ];
}

[Service, Description("编写动画")]
[PageRouter<Control, DiDocsPage>(Target = "BasicsAnimationDocs", ContainerName = DocsModuleCfg.Module, ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(BasicsAnimationDocsViewModel))]
public partial class BasicsAnimationDocsViewModel : AvaloniaBasicsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(BasicsAnimationDocsViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public BasicsAnimationDocsViewModel() { }
    public override string Title => "编写动画";
    public override string Summary => "从当前值平滑过渡到新值，用 Transition；需要控制多个时间点、停顿或重复节奏，用 Animation 和 KeyFrame。";
    public override IReadOnlyList<DocsSection> Sections { get; } = [
        new("过渡：指针移入时淡化，移出时恢复", "把 Style 放入 UserControl.Styles，把 Border 放在页面内容中。样式决定 Opacity 的目标值；DoubleTransition 负责在值改变时插值。过渡要装在常驻元素上，两次变化才都有效。",
            """
            <UserControl.Styles>
                <Style Selector="Border.preview:pointerover">
                    <Setter Property="Opacity" Value="0.65" />
                </Style>
            </UserControl.Styles>
            <Border Classes="preview" Padding="16" Background="{DynamicResource ScaffoldSurfaceContainerBrush}">
                <Border.Transitions>
                    <Transitions><DoubleTransition Property="Opacity" Duration="0:0:0.18" /></Transitions>
                </Border.Transitions>
                <TextBlock Text="移入查看过渡" />
            </Border>
            """, "XML"),
        new("关键帧：让提示先亮起，再回到原值", "把下面的 Style 放入页面 Styles，并给提示元素设置 Classes=\"pulse\"。Cue 是本次动画的相对进度，Duration 是整段时长；此例播放一次。不要给整页加永久循环来表示一次性的成功反馈。",
            """
            <Style Selector="Border.pulse">
                <Style.Animations>
                    <Animation Duration="0:0:0.6">
                        <KeyFrame Cue="0%"><Setter Property="Opacity" Value="0.65" /></KeyFrame>
                        <KeyFrame Cue="40%"><Setter Property="Opacity" Value="1" /></KeyFrame>
                        <KeyFrame Cue="100%"><Setter Property="Opacity" Value="0.65" /></KeyFrame>
                    </Animation>
                </Style.Animations>
            </Style>
            """, "XML"),
        new("项目参考与排错", "MainPage.axaml 的菜单展开使用 DoubleTransition，NavigationLogo.axaml 使用 KeyFrame。过渡只在值发生变化时播放；若一开始就把 IsVisible 设为 false，元素不会显示退场过程。需要淡出后隐藏时，先完成淡出，再隐藏。")
    ];
}

[Service, Description("编写模板")]
[PageRouter<Control, DiDocsPage>(Target = "BasicsTemplateDocs", ContainerName = DocsModuleCfg.Module, ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(BasicsTemplateDocsViewModel))]
public partial class BasicsTemplateDocsViewModel : AvaloniaBasicsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(BasicsTemplateDocsViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public BasicsTemplateDocsViewModel() { }
    public override string Title => "编写模板";
    public override string Summary => "想改变一条数据的显示方式，用 DataTemplate；想改变控件内部由哪些元素组成，用 ControlTemplate。两者读取的数据来源不同。";
    public override IReadOnlyList<DocsSection> Sections { get; } = [
        new("DataTemplate：每个字符串显示一行", "此例假定页面 VM 有 Names 字符串集合，x 前缀为页面已有的 XAML 命名空间。ItemsSource 从页面 VM 取集合；进入 ItemTemplate 后，Binding 的对象是一条字符串，不再是页面 VM。换成对象列表时，把 x:DataType 改为行模型类型，再绑定其属性。",
            """
            <ListBox ItemsSource="{Binding Names}">
                <ListBox.ItemTemplate>
                    <DataTemplate x:DataType="x:String">
                        <TextBlock Margin="8,4" Text="{Binding .}" />
                    </DataTemplate>
                </ListBox.ItemTemplate>
            </ListBox>
            """, "XML"),
        new("ControlTemplate：把按钮内容放进圆角边框", "把有键的 ControlTheme 放入页面资源，再通过 Theme 显式应用。TemplateBinding 从被模板化的 Button 取属性；ContentPresenter 呈现调用者传入的文字或控件。不传递 Content，按钮就可能只剩边框。",
            """
            <UserControl.Resources>
                <ControlTheme x:Key="RoundedAction" TargetType="Button">
                    <Setter Property="Background" Value="{DynamicResource ScaffoldPrimaryContainerBrush}" />
                    <Setter Property="Foreground" Value="{DynamicResource ScaffoldOnPrimaryContainerBrush}" />
                    <Setter Property="Padding" Value="12,6" />
                    <Setter Property="Template">
                        <ControlTemplate>
                            <Border CornerRadius="8" Background="{TemplateBinding Background}" Padding="{TemplateBinding Padding}">
                                <ContentPresenter Content="{TemplateBinding Content}" ContentTemplate="{TemplateBinding ContentTemplate}" />
                            </Border>
                        </ControlTemplate>
                    </Setter>
                </ControlTheme>
            </UserControl.Resources>
            <Button Theme="{StaticResource RoundedAction}" Content="查看记录" />
            """, "XML"),
        new("上线前检查模板状态", "重写模板也替换了原模板里的视觉状态。上例只演示结构，实际按钮还要验证悬停、按下、禁用和键盘焦点。可参考 MainPage.axaml 中的 WorkspaceTabAction；只改配色而不改结构时，应回到第一章用 Style。")
    ];
}

[Service, Description("编写依赖属性")]
[PageRouter<Control, DiDocsPage>(Target = "BasicsPropertyDocs", ContainerName = DocsModuleCfg.Module, ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(BasicsPropertyDocsViewModel))]
public partial class BasicsPropertyDocsViewModel : AvaloniaBasicsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(BasicsPropertyDocsViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public BasicsPropertyDocsViewModel() { }
    public override string Title => "编写依赖属性（StyledProperty）";
    public override string Summary => "要让自定义控件的属性可以被 AXAML 赋值、绑定和 Style Setter 设置，在 Avalonia 中通常注册 StyledProperty，而不是使用 WPF 的 DependencyProperty。普通 ViewModel 属性仍然使用项目的属性变更通知机制。";
    public override IReadOnlyList<DocsSection> Sections { get; } = [
        new("第一步：注册并包装属性", "下面是 PageFooter.PageSize 的核心写法，位于 PageFooter 类内部。注册时指定拥有者、值类型、属性名、默认值和校验；静态字段只注册一次，CLR 包装器通过 GetValue/SetValue 访问当前实例的值，不要再维护一份独立字段。",
            """
            public static readonly StyledProperty<int> PageSizeProperty =
                AvaloniaProperty.Register<PageFooter, int>(nameof(PageSize), 10,
                    validate: size => size > 0, defaultBindingMode: BindingMode.TwoWay);

            public int PageSize {
                get => GetValue(PageSizeProperty);
                set => SetValue(PageSizeProperty, value);
            }
            """),
        new("第二步：在页面上使用", "在页面根节点声明 xmlns:controls=\"using:Scaffold.Resources.Controls\"。RowsPerPage 是 VM 的可写整数属性，需要通知外部变化。PageFooter 把 PageSize 的默认绑定方向设为 TwoWay，因此控件内部换页大小也能写回 VM。",
            "<controls:PageFooter PageSize=\"{Binding RowsPerPage}\" />", "XML"),
        new("第三步：响应变化，保留外部绑定", "不要只在 CLR setter 中刷新界面：样式、绑定和动画改变有效值时也应生效。PageFooter.axaml.cs 重写 OnPropertyChanged，先调用基类，再按 change.Property 判断是否刷新分页；构造期间子控件可能尚未就绪，要做空检查。控件自身因用户操作更新分页值时使用 SetCurrentValue，不要用本地赋值替换调用方的绑定。",
            "SetCurrentValue(PageSizeProperty, size);"),
        new("何时不选 StyledProperty？", "控件要向外暴露由字段保存的状态、需要通知但不需要样式 Setter 时，可考虑 DirectProperty；要给其他控件附加额外信息时使用附加属性，而不是要求每个控件都继承你的类。普通业务数据无需注册为 Avalonia 属性。")
    ];
}
