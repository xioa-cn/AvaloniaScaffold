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
[Description("颜色资源选用指南")]
[PageRouter<Control, DiDocsPage>(Target = "ColorRolesDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(ResourcesDocsColorRolesViewModel))]
public partial class ResourcesDocsColorRolesViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(ResourcesDocsColorRolesViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public ResourcesDocsColorRolesViewModel() { }

    public string PageTitle => "资源文档";
    public string Breadcrumb => "开发文档  /  资源  /  颜色资源选用指南";
    public string Title => "颜色资源选用指南：这个位置该用什么颜色？";
    public string Summary => "先问这个位置是页面底色、内容容器、操作还是状态，再选背景；文字与图标选对应的 On 色。使用标准控件且没有特殊语义时，最好的选择常常是不设颜色，让模板负责。以下按本项目实际提供的颜色角色说明。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("先按控件找答案：哪些地方不用配色？", "普通按钮、文本框、数字框、密码框、日期选择器、开关、单选框、复选框、滑块和滚动条，先用默认模板。选中、按下、拖动和键盘焦点不是同一状态，不要给整个控件设一个本地 Background 来覆盖所有状态。只读字段仍须能读清，用普通正文色配只读说明；禁用才交给禁用模板。展开的下拉框、菜单、日期弹层也要单独检查，不能只看控件收起时的外观。"),
        new("工作区、树、标签页、表格：层级与选择分开画", "工作区底用 Background；侧栏底用 SidebarSurface；树节点、标签和表格行默认沿用各自的模板。自绘时，未选中行可透明以露出容器；选中面用 PrimaryContainer 搭 OnPrimaryContainer，键盘焦点另画焦点边框。表格标题用 OnSurface，单位、时间和次要列用 OnSurfaceVariant，行间细线用 OutlineVariant。斑马纹只表示行分隔，不要与选中、告警或禁用共用一种高亮。"),
        new("等待、空状态、无权限：不是三种错误", "确定进度和忙碌动画优先使用 ProgressBar 等默认模板；自绘时可用主色作进度、弱表面色作轨道，另给出百分比或“正在同步”。空列表用 OnSurface 写“暂无设备”，OnSurfaceVariant 解释如何添加，添加按钮才用 Primary。权限受限用锁图标和原因；只读不等于无权限，空列表也不要用 Error。网络失败则给出错误描述和可执行的重试操作。"),
        new("业务状态、图表和日志：别让换主题改变含义", "通知成功、信息、警告、错误优先用通知组件自身的等级资源。自绘设备在线、离线、告警时，颜色旁保留状态文字或不同图标；离线不是必然故障。趋势图的坐标文字用 OnSurfaceVariant，网格线用 OutlineVariant；只有单条强调曲线适合直接用 Primary。多条数据系列需要稳定的系列色、图例和线型，不能让告警红同时代表一条普通曲线。日志级别同理：错误文字可用 Error，普通正文用 OnSurface。项目未发布通用的 ScaffoldSuccessBrush 或图表系列色。"),
        new("图片、渐变和代码绘图：什么时候用 Color", "照片、设备原图及品牌原稿通常保留原色；工具栏里的单色矢量图标则跟随所在按钮前景。渐变的 GradientStop.Color 需要颜色值，不能传 Brush。下面仅示意装饰渐变；如果还要在渐变上放文字，应检查整段背景的可读性，不要假定一个 On 色适用于两个端点。代码中缓存一个 Color 是快照，不会自动刷新；可绑定的属性优先保留动态资源引用。",
            """
            <LinearGradientBrush>
                <GradientStop Offset="0" Color="{DynamicResource ScaffoldPrimaryColor}" />
                <GradientStop Offset="1" Color="{DynamicResource ScaffoldSecondaryColor}" />
            </LinearGradientBrush>
            """, "XML"),
        new("如何把角色名写成资源键", "下文的“背景 → 前景”表示一对颜色，不是渐变方向。例如 PrimaryContainer → OnPrimaryContainer：Border.Background 使用 ScaffoldPrimaryContainerBrush，里面的文字和图标使用 ScaffoldOnPrimaryContainerBrush。Background、Foreground、BorderBrush、Fill、Stroke 要 Brush；GradientStop.Color 等要 Color。两种属性都用 DynamicResource，不能把 Brush 键交给 Color 属性。",
            """
            <Border Padding="12" Background="{DynamicResource ScaffoldPrimaryContainerBrush}">
                <TextBlock Text="当前方案" Foreground="{DynamicResource ScaffoldOnPrimaryContainerBrush}" />
            </Border>
            """, "XML"),
        new("页面、侧栏、正文和辅助文字", "整页画布用 Background → OnBackground；普通内容区用 Surface → OnSurface。两组目前同色，按用途选可避免以后修改页面底色时误改卡片。侧栏底用 SidebarSurface，正文用 OnSurface。副标题、字段说明、时间戳和次要图标用 OnSurfaceVariant；需要整块中性衬底时用 SurfaceVariant → OnSurfaceVariant。不要用 Outline 作说明文字，也不要把次要说明画成禁用态。"),
        new("卡片、分组、浮层：选哪一级 SurfaceContainer？", "容器正文用 OnSurface，辅助信息用 OnSurfaceVariant。SurfaceContainerLowest 用于最贴近底层的内容面；SurfaceContainerLow 适合平铺卡片、侧面板；SurfaceContainer 适合一般分组；SurfaceContainerHigh 适合需要从页面突出的通知卡或浮层；SurfaceContainerHighest 用于与邻近表面区分最强的小区域。它们代表层级，不表示成功、危险或选中，也不是越高越亮。SurfaceDim 和 SurfaceBright 用于明确需要偏暗或偏亮的中性表面，与容器层级不是同一套刻度。"),
        new("主操作、次操作、第三强调色怎么选？", "Primary 用于本页最重要的动作（保存、提交）或主选中指示；Secondary 用于确实需要强调但次于主操作的动作；取消、返回通常保留默认中性按钮即可。Tertiary 用于与主流程并列、需要区分的标签或辅助强调，不代表警告。Error 留给失败、输入错误或需要强调后果的破坏性操作。信息相同的操作在不同页面应保持同一角色。"),
        new("强调色的完整配对：普通、Container、Solid", "每行从左到右是普通填充、较柔和的容器、实色填充；箭头右侧是放在该背景上的文字或图标。普通配对用于主要操作；Container 配对适合横幅、标签、选中行等较大面积；Solid 配对适合需要稳定实色的标记，不要把它当作 Hover 或 Pressed。即使某套主题里 Primary 和 PrimarySolid 看起来相同，也按用途选。",
            """
            Primary → OnPrimary         | PrimaryContainer → OnPrimaryContainer     | PrimarySolid → OnPrimarySolid
            Secondary → OnSecondary     | SecondaryContainer → OnSecondaryContainer | SecondarySolid → OnSecondarySolid
            Tertiary → OnTertiary       | TertiaryContainer → OnTertiaryContainer   | TertiarySolid → OnTertiarySolid
            Error → OnError             | ErrorContainer → OnErrorContainer         | ErrorSolid → OnErrorSolid
            """, "text"),
        new("表单、列表、表格与导航", "TextBox、ComboBox、CheckBox、列表项和表格行优先用默认模板，保留输入、选择、校验和禁用反馈。自绘行：普通行用 Surface 与 OnSurface，分隔线用 OutlineVariant，选中行可用 PrimaryContainer 与 OnPrimaryContainer。普通文本图标跟随文字前景；放在选中行或实色按钮里的图标也应跟着换 On 色。需要明确可见的输入边界用 Outline；不要在列表模板中铺不透明背景盖住选中或悬停状态。"),
        new("悬停、按下、焦点、禁用、链接", "这些是同一个控件的操作状态，不要用 Secondary、Tertiary 或 Error 轮流表示。标准按钮、输入框和链接保持 Semi 模板。维护自定义控件模板时可参照 SemiColorPrimaryPointerover、SemiColorPrimaryActive 和浅填充 SemiColorPrimaryLight 等同组状态；键名以 UrsaResources.ApplyAccent 的实际映射为准。键盘焦点用 SemiColorFocusBorder；链接的普通、悬停、按下和已访问分别对应 SemiColorLink、SemiColorLinkPointerover、SemiColorLinkActive、SemiColorLinkVisited。禁用用 SemiColorDisabledText、DisabledFill、DisabledBorder、DisabledBackground（后三者同样带 SemiColor 前缀），不要把禁用误画成错误。"),
        new("通知、校验、危险操作与业务状态", "表单错误可用 Error 作文字或图标，并写明原因；整块错误提示用 ErrorContainer → OnErrorContainer；确认删除等破坏性主操作可用 Error → OnError。成功、警告、信息不是 Secondary、Tertiary、Primary 的别名。本项目 DynamicPalette 没有对应的三组 Scaffold 成功、警告、信息色；使用通知服务时传 NotificationType，让模板读取 NotificationCard{type}IconForeground。设备运行、停机、告警或图表分类若需自绘，应定义业务专用的明暗资源，并用文字、图标或线型区分，不要借品牌色冒充状态。"),
        new("反色提示、浮层遮罩、阴影和着色", "自绘反色短提示可用 InverseSurface → InverseOnSurface；该表面上的强调操作可用 InversePrimary。模态背景用 Scrim，并仅对遮罩层施加透明度，避免弹窗内容也变淡。Shadow 是阴影色，不是边框色；SurfaceTint 用于确实需要主色调染色的叠层，不是卡片必须使用的背景。普通卡片先靠 SurfaceContainer 层级和 OutlineVariant 区分。",
            """
            <Grid>
                <Border Background="{DynamicResource ScaffoldScrimBrush}" Opacity="0.4" />
                <Border HorizontalAlignment="Center" VerticalAlignment="Center" Padding="20"
                        Background="{DynamicResource ScaffoldSurfaceContainerHighBrush}">
                    <TextBlock Text="确认操作" Foreground="{DynamicResource ScaffoldOnSurfaceBrush}" />
                </Border>
            </Grid>
            """, "XML"),
        new("品牌、头像和标识：哪些键不要借用？", "Seed 用于展示选中的种子色，例如配色预览；普通按钮用 Primary，而非直接用 Seed 配白字。NavLogoEdgeCore、NavLogoSheen、NavLogoFold、NavLogoInk 是导航标识的边芯、高光、折面和线条专用色，不适合作为通用文本、图标或图表系列色。头像使用完整键 ScaffoldAvatarBackgroundBrush 与 ScaffoldAvatarForegroundBrush；它们是固定品牌渐变与配套前景，不属于随种子变化的语义色，也没有由该渐变派生的 AvatarBackgroundColor。"),
        new("最后检查：换一种主题，还能看懂吗？", "用同一页面切换浅色、深色和另一种种子色；然后检查正文与辅助说明、按钮文字与图标、键盘焦点、悬停、按下、选中、禁用、验证错误，以及弹出层遮罩。遇到看不清的文本，先核对它实际盖在哪个背景上，并换回配套 On 色，不要先写死黑白。完整角色定义在 DynamicPalette.CreateScheme，Scaffold 键和 Semi 映射在 UrsaResources.ApplyVariant。"),
        RoleIndex("完整键名：基础表面与文字", ("Background", "整页画布"), ("OnBackground", "画布上的正文"),
            ("Surface", "普通内容面"), ("OnSurface", "内容面上的标题、正文和图标"),
            ("SurfaceVariant", "与内容面区分的中性衬底"), ("OnSurfaceVariant", "辅助说明、时间、单位"),
            ("SidebarSurface", "侧栏底色"), ("SurfaceDim", "刻意压暗的表面"), ("SurfaceBright", "刻意提亮的表面")),
        RoleIndex("完整键名：容器、边界与浮层", ("SurfaceContainerLowest", "最贴近底层的内容区"),
            ("SurfaceContainerLow", "平铺卡片、面板"), ("SurfaceContainer", "普通分组"),
            ("SurfaceContainerHigh", "浮起的卡片或通知"), ("SurfaceContainerHighest", "需最强层次区分的小区域"),
            ("Outline", "输入边界、明确轮廓"), ("OutlineVariant", "细分隔线、卡片弱边框"),
            ("InverseSurface", "反色提示底"), ("InverseOnSurface", "反色提示文字"), ("InversePrimary", "反色表面上的操作"),
            ("Scrim", "模态遮罩，配合遮罩层透明度"), ("Shadow", "投影用的颜色值"), ("SurfaceTint", "表面着色叠层")),
        AccentIndex("Primary", "完整键名：主色", "本页主操作", "当前方案或主要选中区", "主色实心标记"),
        AccentIndex("Secondary", "完整键名：次色", "次级强调操作", "筛选标签或次要选中区", "次色实心标记"),
        AccentIndex("Tertiary", "完整键名：第三强调色", "与主色区分的辅助强调", "辅助分类标签底", "第三色实心标记"),
        AccentIndex("Error", "完整键名：错误和危险", "错误文字或危险操作底色", "校验错误说明区底色", "实色错误标记"),
        RoleIndex("完整键名：配色预览与导航标识", ("Seed", "种子色预览"), ("NavLogoEdgeCore", "导航标识边芯"),
            ("NavLogoSheen", "标识高光"), ("NavLogoFold", "标识折面"), ("NavLogoInk", "标识线稿")),
        new("已接入：Material 角色输入 → Semi 画刷输出", "左侧是真实输入：UrsaResources.ApplyVariant 从当前 Light 或 Dark 配色读取角色值，并写入右侧已有 Semi 画刷的 Color。括号内是业务页面可引用的同色资源，不是先读 Scaffold 画刷再复制。GetTone 行直接从色阶计算，没有命名的 Scaffold 输入键。",
            string.Join("\n", new[] {
                RoleMap("Primary", "SemiColorFocusBorder、SemiColorLink"), RoleMap("Tertiary", "SemiColorLinkVisited"),
                "GetTone(Primary, 浅35／深85) → SemiColorLinkPointerover", "GetTone(Primary, 浅30／深90) → SemiColorLinkActive",
                RoleMap("Surface", "SemiColorBackground0"), RoleMap("SurfaceContainerLow", "SemiColorBackground1、SemiColorNavBackground"),
                RoleMap("SurfaceContainer", "SemiColorBackground2"), RoleMap("SurfaceContainerHigh", "SemiColorBackground3"),
                RoleMap("SurfaceContainerHighest", "SemiColorBackground4、SemiColorDisabledBorder、SemiColorDisabledBackground"),
                RoleMap("OnSurface", "SemiColorText0、SemiColorText1、SemiColorText2、SemiColorText3"),
                RoleMap("OnSurface", "SemiColorFill0、SemiColorFill1、SemiColorFill2、SemiColorBorder、SemiColorDisabledText、SemiColorDisabledFill")
            }), "text"),
        new("未直接接入：成功、警告、信息、危险和 AI 配色", "以下键存在于本项目使用的 Semi.Avalonia 12.1.0.1，但项目没有为它们指定 Material 输入。它们保留 Semi 资源的定义，并非不支持明暗主题。例如 ScaffoldErrorBrush 存在，却没有映射到 SemiColorDanger。",
            string.Join("\n", new[] {
                Unmapped("Danger", "", "Pointerover", "Active", "Light", "LightPointerover", "LightActive"),
                Unmapped("Warning", "", "Pointerover", "Active", "Light", "LightPointerover", "LightActive"),
                Unmapped("Success", "", "Pointerover", "Active", "Disabled", "Light", "LightPointerover", "LightActive"),
                Unmapped("Information", "", "Pointerover", "Active", "Disabled", "Light", "LightPointerover", "LightActive"),
                Unmapped("AIGeneral", "", "Pointerover", "Active", "Disabled"), Unmapped("AIPurple", "", "Pointerover", "Active", "Disabled"),
                Unmapped("AIBackgroundTop", "", "Pointerover", "Active"), Unmapped("AIBackgroundBottom", "", "Pointerover", "Active")
            }), "text"),
        new("未直接接入：系统颜色、遮罩和阴影", "不要按名字猜映射：ScaffoldScrimBrush 没有写入 SemiColorOverlayBackground；ScaffoldShadowBrush 也没有写入 SemiColorShadow。以下各项没有项目输入键。",
            Unmapped("", "OverlayBackground", "Shadow", "Black", "White", "Window", "WindowText", "ButtonFace", "ButtonText", "GrayText", "Highlight", "HighlightBackground", "HighlightText", "Hotlight"), "text"),
        new("已接入：强调色状态逐项映射与深色模板覆盖", "普通填充取 Solid 角色，状态画刷取同色族的色阶。GetTone 只标一个数字时，浅色和深色都用这个值。末尾两项深色模板键直接引用 Scaffold 画刷，不经过 SetSemiBrush。",
            string.Join("\n", new[] {
                AccentStates("Primary"), AccentStates("Secondary"), AccentStates("Tertiary"),
                "GetTone(Primary, 浅80／深30) → SemiColorPrimaryDisabled", "GetTone(Secondary, 浅80／深30) → SemiColorSecondaryDisabled",
                "仅深色：ScaffoldPrimaryBrush → ButtonDefaultPrimaryForeground", "仅深色：ScaffoldSecondaryBrush → ButtonDefaultSecondaryForeground"
            }), "text")
    ];

    private static string RoleMap(string role, string outputs) =>
        $"scheme[\"{role}\"]（Scaffold{role}Color / Scaffold{role}Brush）→ {outputs}";

    private static string Unmapped(string family, params string[] suffixes) =>
        string.Join("\n", suffixes.Select(suffix => $"无 Material 输入 → SemiColor{family}{suffix}"));

    private static string AccentStates(string family) => string.Join("\n", new[] {
        RoleMap(family + "Solid", "SemiColor" + family),
        $"GetTone({family}, 35) → SemiColor{family}Pointerover", $"GetTone({family}, 30) → SemiColor{family}Active",
        $"GetTone({family}, 浅95／深20) → SemiColor{family}Light", $"GetTone({family}, 浅90／深25) → SemiColor{family}LightPointerover",
        $"GetTone({family}, 浅85／深30) → SemiColor{family}LightActive"
    });

    private static DocsSection RoleIndex(string title, params (string Role, string Usage)[] rows) =>
        new(title, "每行依次为用途、画刷键和颜色值键。业务 AXAML 通过 DynamicResource 引用所需类型。",
            string.Join("\n", rows.Select(row => $"{row.Usage}：Scaffold{row.Role}Brush  /  Scaffold{row.Role}Color")), "text");

    private static DocsSection AccentIndex(string family, string title, string action, string container, string solid) =>
        RoleIndex(title, (family, action), ($"On{family}", "该填充上的文字与图标"),
            ($"{family}Container", container), ($"On{family}Container", "该容器上的文字与图标"),
            ($"{family}Solid", solid), ($"On{family}Solid", "实色块上的文字与图标"));

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
