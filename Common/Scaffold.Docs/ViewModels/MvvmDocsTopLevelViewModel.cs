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
[Description("TopLevel：顶层宿主方法参考")]
[PageRouter<Control, DiDocsPage>(Target = "TopLevelDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsTopLevelViewModel))]
public partial class MvvmDocsTopLevelViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsTopLevelViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsTopLevelViewModel() { }

    public string PageTitle => "MVVM 文档";
    public string Breadcrumb => "开发文档  /  MVVM  /  顶层宿主";
    public string Title => "TopLevel：顶层宿主方法参考";
    public string Summary => "从按钮复制文本、选择文件夹或请求下一帧时，先找这个控件所属的 TopLevel，而不是猜当前主窗口。以下按 Avalonia 12.1.6 区分本类声明的方法、子类重写点和继承成员。平台内部方法、属性访问器、事件访问器及扩展方法不计入本类方法。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("GetTopLevel：从哪个控件发起操作，就传哪个控件", "static TopLevel? GetTopLevel(Visual? visual)。传页面 this、发起事件的按钮或其他 Visual。方法从该对象本身沿视觉父级查找；传入顶层自身会返回自身，传 null 或尚未接入顶层的控件会返回 null。不要在页面构造函数里假定宿主已存在。下面沿用 DIDocsPage.axaml.cs 的复制方式：Clipboard 是宿主属性，SetTextAsync 并非 TopLevel 方法。",
            """
            using Avalonia.Controls;
            using Avalonia.Input.Platform;

            static async Task CopyAsync(Control sender, string text) {
                if (TopLevel.GetTopLevel(sender)?.Clipboard is { } clipboard)
                    await clipboard.SetTextAsync(text);
            }
            """),
        new("TryGetPlatformHandle：取得原生宿主句柄", "IPlatformHandle? TryGetPlatformHandle()。这是实例方法，不传参数。返回对象的 Handle 是原生句柄，HandleDescriptor 描述其种类。并非所有后端都有句柄；在原生互操作前检查 null、平台和描述符，不要把任意句柄当作 Windows HWND，也不要自行释放宿主拥有的句柄。",
            """
            var handle = TopLevel.GetTopLevel(this)?.TryGetPlatformHandle();
            if (handle is not null) Console.WriteLine($"{handle.HandleDescriptor}: {handle.Handle}");
            """),
        new("SetSystemBarColor 与 GetSystemBarColor：配置系统栏颜色", "static void SetSystemBarColor(Control control, SolidColorBrush? color) 和 static SolidColorBrush? GetSystemBarColor(Control control)。control 传顶层或挂到顶层的主视图；color 传纯色画刷，不是颜色字符串。传 null 表示未指定画刷。读取的是该目标的附加属性值，不是从操作系统截取的实际颜色；可见效果取决于平台。",
            """
            TopLevel.SetSystemBarColor(root, new Avalonia.Media.SolidColorBrush(Avalonia.Media.Colors.Navy));
            var configured = TopLevel.GetSystemBarColor(root);
            TopLevel.SetSystemBarColor(root, null);
            """),
        new("SetAutoSafeAreaPadding 与 GetAutoSafeAreaPadding：处理安全区域", "static void SetAutoSafeAreaPadding(Control control, bool value) 和 static bool GetAutoSafeAreaPadding(Control control)。control 同样传主视图或顶层。true 表示由宿主根据安全区域自动调整内边距；页面自行布局时可设 false，避免重复预留空间。getter 返回是否启用，不返回具体边距，也不是用来判断是否有刘海屏。",
            """
            TopLevel.SetAutoSafeAreaPadding(root, true);
            bool automatic = TopLevel.GetAutoSafeAreaPadding(root);
            """),
        new("RequestPlatformInhibition：仅在工作期间抑制应用休眠", "Task<IDisposable> RequestPlatformInhibition(PlatformInhibitionType type, string reason)。当前版本枚举值为 AppSleep；reason 传说明此次工作的非空文本。先 await 请求，再持有返回对象直到工作完成，最后 Dispose。using 可确保异常时也释放。平台不支持时请求没有效果，不可据此承诺屏幕不会熄灭。以下 root 是已取得的 TopLevel，exportAsync 是调用方的导出操作。",
            """
            static async Task ExportAsync(TopLevel root, Func<Task> exportAsync) {
                using var inhibition = await root.RequestPlatformInhibition(
                    PlatformInhibitionType.AppSleep, "正在导出订单报表");
                await exportAsync();
            }
            """),
        new("RequestAnimationFrame：只预约下一帧", "void RequestAnimationFrame(Action<TimeSpan> action)。传一个接收帧时间的委托，不是传播放时长，也不要立刻执行委托。只需重绘时可以忽略时间；计算帧间增量时应与上一帧比较。返回 void，没有取消句柄。持续动画需要在回调中决定是否再次预约。项目的 WelcomeSpinner.Schedule 用 pending 防止同时排队，并在不可见或速度为零时停止。",
            """
            TopLevel.GetTopLevel(this)?.RequestAnimationFrame(frameTime => {
                if (IsEffectivelyVisible) InvalidateVisual();
            });
            """),
        new("构造函数不是创建业务窗口的入口", "公开签名 TopLevel(ITopLevelImpl impl)。TopLevel 是抽象类；impl 表示平台后端实现，不是 VM、IServiceProvider 或父窗口。普通页面通过 GetTopLevel 取得现成宿主，需要桌面窗口时使用 Window。带依赖解析器的构造重载是 internal，不是应用可用的第二个重载。"),
        new("OnOpened 和 OnClosed：由框架传入事件参数", "protected virtual void OnOpened(EventArgs e) 和 protected virtual void OnClosed(EventArgs e)。用于派生宿主在打开或关闭时工作；基类实现引发对应事件。覆写时将收到的 e 原样传给 base，不要调用 OnClosed 来关闭窗口。普通页面要监听时订阅宿主的 Opened、Closed 事件即可，并按生命周期解除订阅。",
            """
            protected override void OnClosed(EventArgs e) {
                base.OnClosed(e);
            }
            """),
        new("OnApplyTemplate：模板应用后取得命名部件", "protected override void OnApplyTemplate(TemplateAppliedEventArgs e)。参数由框架提供，e.NameScope 是本次模板的名称作用域。覆写时调用 base.OnApplyTemplate(e)，不要自己 new 参数触发模板流程。TopLevel 自身在这里查找 PART_VisualLayerManager；重新应用模板时不能继续假定旧部件有效。"),
        new("OnPropertyChanged：观察本宿主的 Avalonia 属性", "protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)。由属性系统传入 change，使用 change.Property 判断发生变化的属性，再读取相应值。覆写时把同一对象传给 base.OnPropertyChanged(change)。它不是 VM 的 INotifyPropertyChanged，也不应用它手工触发界面刷新。"),
        new("InvalidateMirrorTransform：顶层不镜像自身", "protected internal override void InvalidateMirrorTransform()。无参数。它是视觉树用于重新评估镜像变换的回调；TopLevel 的重写刻意不做事，避免对顶层自身施加镜像。业务页面要改变阅读方向，应设置 FlowDirection，而不是调用这个方法。"),
        .. InheritedMethods()
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
