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
[Description("Ursa 与 Semi：让常用控件跟随主题")]
[PageRouter<Control, DiDocsPage>(Target = "UrsaResourcesDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ResourcesDocsUrsaViewModel))]
public partial class ResourcesDocsUrsaViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ResourcesDocsUrsaViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ResourcesDocsUrsaViewModel() { }

    public string PageTitle => "资源文档";
    public string Breadcrumb => "开发文档  /  资源  /  Ursa 控件与主题";
    public string Title => "Ursa 与 Semi：让常用控件跟随主题";
    public string Summary => "普通按钮、输入框和选择器优先保留默认模板。只有需要强调主操作、绘制卡片或自定义内容时，才用 DynamicResource 指定项目的主题画刷。背景和前景要成对选择，否则浅色模式看得清，深色模式却可能读不出来。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("主题从哪里来？", "Scaffold.Resources/App.axaml 在 Application.Styles 中加载 Themes/UrsaResources.axaml，后者引入 SemiTheme、ColorPickerSemiTheme 和 UrsaSemiTheme。普通 Avalonia 控件和 Ursa 扩展控件都由宿主提供样式，模块页面无需重复加载。UrsaResources 按 Light、Dark 分别提供画刷，并在配色改变时更新它们。需要随主题变化的颜色用 DynamicResource；StaticResource 可以引用固定的控件模板，但模板内会变的颜色仍应动态引用。"),
        new("MaterialColorUtilities 怎么接到 Ursa？", "MaterialColorUtilities 只负责算颜色，不加载 Ursa 样式。DynamicPalette.Create 接收不透明种子色，用 Hct.FromInt 取得色相，再用 TonalPalette 建立主色、辅助色和第三色等色阶。项目按用途从色阶中取值，组成 Light 和 Dark 两套配色，最后应用对比度调整。中性色使用灰阶，不是每个表面都染上主色。Ursa 的控件模板仍来自 UrsaSemiTheme。"),
        new("同一个主题色，两个使用入口", "UrsaResources.ApplyVariant 为浅色和深色分别做映射。例如把配色中的 Primary 写入 SemiColorFocusBorder，使用这个资源的输入框焦点边框便能换色；同时把 Primary 写成 ScaffoldPrimaryColor 和 ScaffoldPrimaryBrush，供业务页面引用。ApplyAccent 还分别设置悬停、按下和禁用等状态的 Semi 画刷，而不是把所有状态都设成同一个主色。已有的可变画刷会更新 Color，因此不需要重建页面。"),
        new("开发页面：消费主题资源，不另算一套颜色", "普通 Ursa 控件保留默认模板；自绘区域通过 DynamicResource 取 Scaffold 画刷。下面的卡片用 PrimaryContainer 作背景、OnPrimaryContainer 作文字，两者在浅色和深色下各有对应值。不要在 ViewModel 初始化时把 CurrentColors.Light 的某个颜色缓存为固定画刷，否则切换模式后不会自动选中 Dark 的值。",
            """
            <Border Padding="12" Background="{DynamicResource ScaffoldPrimaryContainerBrush}">
                <TextBlock Text="当前方案" Foreground="{DynamicResource ScaffoldOnPrimaryContainerBrush}" />
            </Border>
            """, "XML"),
        new("开发表现设置：换主色和换明暗是两件事", "应用初始化且加载 UrsaResources 后，在 UI 线程调用 Scaffold.Resources.Themes.ThemeManager。用 SetPalette 选择预设，或用 SetSeedColor 指定不透明自定义颜色，二选一即可；SetMode 独立选择 Light、Dark 或 Default（跟随系统）。这些调用立即改变当前应用，不等于保存偏好。需要下次启动还原时，沿用外观设置页的 AppearancePreferences 保存和恢复流程。",
            """
            ThemeManager.SetSeedColor("#006A60");
            ThemeManager.SetMode(ThemeVariant.Dark);
            """),
        new("维护主题：什么时候需要改映射？", "新增业务卡片或按钮，先复用现有语义画刷。确实需要一个新的全局颜色角色时，在 DynamicPalette.CreateScheme 中同时定义浅色和深色取值；UrsaResources 遍历配色表时会按 Scaffold〈角色名〉Color 和 Scaffold〈角色名〉Brush 发布资源。如果还要改变某个 Ursa 控件的默认外观，再查它的模板实际读取哪个 Semi 资源键，在 ApplyVariant 中映射。新增 Scaffold 键不会自动改变第三方模板；升级 Semi 后若提示键不存在，先核对键名和画刷类型。"),
        new("Button：普通操作用默认样式，主操作才强调", "刷新、取消等次要操作直接使用 Button，保留模板的悬停、按下、焦点与禁用状态。主操作可参考 AuthPage 的做法：在页面 Styles 中定义按钮类，把 ScaffoldPrimaryBrush 与 ScaffoldOnPrimaryBrush 配对。类名由选择器定义，不要只复制 Classes 而漏掉 Style。示例使用独立的 saveAction 类名。",
            """
            <UserControl.Styles>
                <Style Selector="Button.saveAction">
                    <Setter Property="Background" Value="{DynamicResource ScaffoldPrimaryBrush}" />
                    <Setter Property="Foreground" Value="{DynamicResource ScaffoldOnPrimaryBrush}" />
                </Style>
            </UserControl.Styles>
            <StackPanel Orientation="Horizontal" Spacing="8">
                <Button Content="取消" />
                <Button Classes="saveAction" Content="保存" Command="{Binding SaveCommand}" />
            </StackPanel>
            """, "XML"),
        new("Border 与 TextBlock：先选表面，再选文字", "普通卡片使用 SurfaceContainer 系列背景，正文用 OnSurface，次要说明用 OnSurfaceVariant，细边框用 OutlineVariant。强调区域如果换成 ScaffoldPrimaryContainerBrush，区域内的文字和图标也应换成 ScaffoldOnPrimaryContainerBrush，而不是沿用白色。",
            """
            <Border Padding="16" CornerRadius="12" BorderThickness="1"
                    Background="{DynamicResource ScaffoldSurfaceContainerLowBrush}"
                    BorderBrush="{DynamicResource ScaffoldOutlineVariantBrush}">
                <StackPanel Spacing="4">
                    <TextBlock Text="设备名称" Foreground="{DynamicResource ScaffoldOnSurfaceBrush}" />
                    <TextBlock Text="用于在列表中识别设备" Foreground="{DynamicResource ScaffoldOnSurfaceVariantBrush}" />
                </StackPanel>
            </Border>
            """, "XML"),
        new("TextBox、ComboBox 与 CheckBox：让模板负责交互颜色", "输入框和选择器通常只绑定值、设置宽度，不指定固定的白底黑字。Semi 的默认样式会处理边框、焦点和禁用外观；不要为了统一背景去覆盖下拉项或勾选标记的所有状态。需要解释字段时，用独立的次要文字，不把说明颜色套在整个表单上。",
            """
            <StackPanel Spacing="8">
                <TextBox Text="{Binding DeviceName}" />
                <ComboBox ItemsSource="{Binding Modes}" SelectedItem="{Binding SelectedMode}" />
                <CheckBox Content="启用设备" IsChecked="{Binding Enabled}" />
            </StackPanel>
            """, "XML"),
        new("ListBox 与 Ursa 导航：保留选中态", "列表和导航项的背景、前景交给容器模板。自定义列表项时，主文字可继承容器前景，不要给整行铺一个不透明的固定背景遮住选中态。Ursa 控件使用 using:Ursa.Controls 命名空间；下面的 NavMenu 与项目 BtnAuthDemoPage 使用同一套 UrsaSemiTheme，无需再为每个导航项绘制悬停色。",
            """
            <ursa:NavMenu xmlns:ursa="using:Ursa.Controls">
                <ursa:NavMenuItem Header="设备概览" />
                <ursa:NavMenuItem Header="运行记录" />
            </ursa:NavMenu>
            """, "XML"),
        new("图标：按钮里继承前景，独立图标显式指定", "按钮中的图标应跟随按钮文字，避免主按钮切换配色后仍显示黑色图形。独立的单色 Path 可以把 Fill 绑定到语义画刷。Foreground、Background、BorderBrush 和 Fill 需要的是 Brush，使用 Scaffold…Brush；只有属性本身要求 Color 时才选 Scaffold…Color。",
            """
            <Path Width="16" Height="16" Stretch="Uniform" Data="M0,0 L12,6 L0,12 Z"
                  Fill="{DynamicResource ScaffoldOnSurfaceVariantBrush}" />
            """, "XML"),
        new("验收：同时检查主题、配色和操作状态", "先在浅色和深色之间切换，再更换一次主题主色：主按钮应改变配色，文字仍清晰，卡片边界仍可辨认。用键盘 Tab 检查焦点，移入并按下按钮，禁用输入框，展开下拉列表并选中一行。只有某个控件没有跟随时，先查局部固定色、同名资源和自定义模板，不要为整页再加载一套主题。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}