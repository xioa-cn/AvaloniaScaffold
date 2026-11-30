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
[Description("IDesktopToplevel：操作桌面主窗口")]
[PageRouter<Control, DiDocsPage>(Target = "IDesktopToplevelDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsIDesktopToplevelViewModel))]
public partial class MvvmDocsIDesktopToplevelViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsIDesktopToplevelViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsIDesktopToplevelViewModel() { }

    public string PageTitle => "MVVM 文档";
    public string Breadcrumb => "开发文档  /  MVVM  /  IDesktopToplevel";
    public string Title => "IDesktopToplevel：操作桌面主窗口";
    public string Summary => "登录页和工作区共用一个桌面窗口。业务代码可以注入 IDesktopToplevel 来更换内容、调整尺寸或请求关闭；能解析这个服务，并不表示主窗口已经创建。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("什么时候注册进容器？", "MvvmModule 的静态构造函数先在 SharedServiceCollection 登记 IDesktopToplevel 的创建工厂，不是在 RegisterTypes 中创建窗口。Program.Main 调用 AddSharedService() 时才把登记项作为单例加入父服务集合，接着 BuildServiceProviderAndOpenChild() 构建容器。模块子容器共享父容器的实例，业务模块不需要重复注册。"),
        new("Window(Func<Window> func)：指定去哪里取窗口", "UseModule() 之后、BuildAvaloniaApp() 之前，Program 调用 UseDesktopToplevel()。它解析共享服务（首次解析时工厂创建 DesktopToplevel），然后调用 Window(func) 保存取窗函数。此时不会执行函数，也不会创建或显示窗口。默认函数读取桌面生命周期的 MainWindow；如果主窗口还未赋值，或者宿主是单视图，执行函数时会抛出异常。",
            """
            desktopToplevel.Window(() =>
                (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow
                ?? throw new InvalidOperationException("桌面主窗口尚未初始化。"));
            """),
        new("第一次操作时才拿到窗口", "AvaloniaStartup.StartupView 的 AfterSetup 回调先从模块容器按键解析 Window，赋给 desktop.MainWindow，再设置窗口数据上下文、创建启动页。以登录流程为例，LoginViewModel.ConstructionInitialization 调用 LoginWorkspaceHost.ConfigureLoginWindow，其中 GetCurrentState() 需要窗口：若缓存为空，这时才执行取窗函数，并缓存返回的实例。不必等窗口显示。之后再次调用 Window(func) 只替换函数，不清空已有缓存，不能据此切换已缓存的窗口。"),
        new("同步与异步怎么选？", "同步读写窗口的方法要在 UI 线程调用。异步方法把窗口操作调度到 UI 线程；除 ChangeSizeAsync 外，当前异步实现会在调度前先读取目标，必要时在调用线程执行取窗函数，再在 UI 线程校验实例。自定义取窗函数不要假定它一定在 UI 线程运行。"),
        new("SetContent(Control content)：在原窗口换页", "将传入的控件赋给窗口的 Content。适用于从登录页进入工作区：换的是内容，不是 MainWindow，也不会打开第二个窗口。"),
        new("SetDecorations(WindowDecorations decorations)：改变系统装饰", "设置标题栏、边框等系统装饰，并返回修改前的模式。登录页临时去掉装饰时，保存返回值，进入工作区后再恢复。",
            "var previous = desktop.SetDecorations(WindowDecorations.None);\n// 切回工作区时恢复\ndesktop.SetDecorations(previous);"),
        new("ChangeSize(Size size) 与 ChangeSizeAsync(Size size)：调整尺寸", "宽高以设备无关像素计，必须是有限正数。Windows、Linux 和 macOS 共用一套边界计算：对已显示的普通窗口，使用桌面定位倍率将尺寸换算为屏幕坐标，按所在显示器的可用区域限制大小和位置，并尊重窗口最小、最大尺寸。空间充足时围绕原中心放大，贴边时向内移动；如果桌面系统接管窗口定位，最终位置由系统决定。未显示或非普通状态时只设置尺寸。ChangeSize 启动后返回；需要等待动画完成时使用 await ChangeSizeAsync。新的尺寸请求、关闭、隐藏窗口或离开普通状态都可能取消动画。",
            "await desktop.ChangeSizeAsync(new Size(1024, 720));"),
        new("SetWindowState(WindowState state) 与 SetWindowStateAsync(WindowState state)", "设置 Normal、Minimized、Maximized 或 FullScreen。同步方法立即赋值；异步方法可等待 UI 线程完成赋值。登录流程先检查状态，若原来最大化或全屏，先恢复 Normal，再设置登录窗口尺寸。"),
        new("GetCurrentSize()、GetCurrentPosition()、GetCurrentState()：读取窗口信息", "GetCurrentSize 返回 Size，取自 ClientSize，是客户区的实际尺寸，不含系统边框，单位为设备无关像素。GetCurrentPosition 返回 PixelPoint，是屏幕上的物理像素坐标，不能直接与前者相加。GetCurrentState 返回当前 WindowState，用于判断是否最大化、最小化、全屏或处于正常状态。"),
        new("SetTopmost(bool isTopmost) 与 SetTopmostAsync(bool isTopmost)", "传 true 置顶，传 false 取消置顶。同步版本在 UI 线程直接设置 Topmost；异步版本等待该属性设置完成。置顶不是模态显示，不会禁止操作其他窗口。"),
        new("SetDraggable(bool enable) 与 SetDraggableAsync(bool enable)", "无系统标题栏时，可传 true 启用客户区拖动：窗口收到尚未处理的鼠标左键单击按下事件时开始移动。传 false 移除处理，不影响系统标题栏拖动。异步版本等待事件处理器在 UI 线程完成安装或移除，不是等待一次拖动结束。"),
        new("SetShowInTaskbar(bool show) 与 SetIsHitTestVisible(bool hitTest)", "SetShowInTaskbar 控制窗口是否显示在任务栏，传 false 并不隐藏或关闭窗口。SetIsHitTestVisible 控制窗口是否参与 Avalonia 输入命中测试；传 false 不是禁用单个按钮，也不等于配置操作系统级鼠标穿透。两者均为同步方法。"),
        new("Close() 与 CloseAsync()：请求关闭", "Close 在 UI 线程调用目标窗口的 Close；CloseAsync 可等待该调用执行完毕。关闭处理器仍可以取消请求，所以 await CloseAsync() 不能作为窗口已经关闭的证明。"),
        new("窗口事件：当前实现的限制", "接口声明了三个无参数事件：WindowClosing 表示正在关闭（不是已经关闭），WindowResized 表示尺寸改变，WindowStateChanged 表示窗口状态改变。目前 DesktopToplevel 取窗并缓存时未订阅对应的窗口事件，因此不能依赖这三个事件收到通知，也不能假定关窗后缓存会自动清除。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}