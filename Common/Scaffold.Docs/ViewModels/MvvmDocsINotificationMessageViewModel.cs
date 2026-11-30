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
[Description("INotificationMessage：显示提示与确认")]
[PageRouter<Control, DiDocsPage>(Target = "INotificationMessageDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsINotificationMessageViewModel))]
public partial class MvvmDocsINotificationMessageViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsINotificationMessageViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsINotificationMessageViewModel() { }

    public string PageTitle => "MVVM 文档";
    public string Breadcrumb => "开发文档  /  MVVM  /  INotificationMessage";
    public string Title => "INotificationMessage：显示提示与确认";
    public string Summary => "保存成功时只需告诉用户结果；覆盖文件前则要等用户选择。两者都调用 ShowAsync：notificationType 表达消息的严重程度，notification 决定显示在哪里、是否提供按钮，以及何时返回。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("什么时候注册？", "MvvmModule 的静态构造函数先向 SharedServiceCollection 登记工厂。Program.Main 调用 AddSharedService() 时，注册项作为单例加入父服务集合；构建模块子容器时，从父容器解析同一个实例供模块注入。注册、构造和注入通知服务都不需要窗口。",
            "SharedServiceCollection.Instance.Register<INotificationMessage>(_ => new NotificationMessage());"),
        new("什么时候取得窗口？", "每次调用 ShowAsync，服务都调度到 UI 线程重新查找宿主，不缓存窗口，也不依赖 IDesktopToplevel。它从桌面窗口列表末尾优先找可见且活动的窗口，其次找可见窗口（两次都排除 DesktopToast），最后回退到 MainWindow。普通通知找不到窗口会抛出 InvalidOperationException；ToastNotification 在非桌面生命周期直接返回 None。窗口内提示还需要可用的覆盖层，宜在界面就绪后调用。"),
        new("Notification：实例的默认展示方式", "这是只读属性。容器注册使用无参构造函数，所以默认是 NotificationKind.Message。ShowAsync 的 notification 参数为 null 时读取这个属性；传入 Modal 等其他值只覆盖本次调用，不影响下一条通知。"),
        new("ShowAsync：参数和返回值", "notificationType 是信息等级（如 Success 或 Warning），message 是正文，title 是标题，不需要可传空字符串。messageBoxButton 指定按钮组合，buttonText 可改按钮文字；showTime 以毫秒计，负数抛出 ArgumentOutOfRangeException。canClose 控制是否提供单独的关闭按钮，并非所有通知都支持。等待任务结束得到 MessageBoxResult，而不是得到一个窗口。",
            """
            Task<MessageBoxResult> ShowAsync(NotificationType notificationType, string message, string title,
                MessageBoxButton? messageBoxButton = null, int showTime = 3000, bool canClose = true,
                NotificationKind? notification = null, NotificationButtonText? buttonText = null);
            """),
        new("Message：窗口顶部的轻提示", "用一句话反馈刚完成的操作，例如“设置已保存”。这是默认消息：在窗口顶部居中显示等级图标和正文，不打断操作，不显示标题、操作按钮或关闭按钮。showTime 为 0 时仍显示 3000 毫秒；提示消失或窗口关闭后返回 None。",
            """
            public class SaveFeedback(INotificationMessage notices) {
                public async Task SavedAsync() {
                    await notices.ShowAsync(NotificationType.Success, "设置已保存", "");
                }
            }
            """),
        new("TNotification：窗口右上角的通知卡片", "适合比一句轻提示更详细、但不必阻断操作的消息。例如用标题“导入完成”配正文“已导入 120 条，跳过 3 条”。卡片显示在当前窗口内，可只展示结果，也可提供操作按钮。"),
        new("BNotification：窗口右下角的通知卡片", "与 TNotification 支持相同的标题、正文和按钮，区别是放在当前窗口右下角。适合不想遮住顶部工具栏的后台任务反馈，例如“报表已导出，是否打开目录？”。它不会弹出独立的桌面窗口。"),
        new("ToastNotification：屏幕右上角的桌面通知", "适合需要在应用窗口之外提示的事件，例如“后台同步完成”。项目创建独立的 DesktopToast 窗口，在屏幕工作区右上角排列；它不是系统通知中心的推送。可带标题和操作按钮；非桌面生命周期不显示，直接返回 None。"),
        new("三种卡片如何结束？", "TNotification、BNotification 和 ToastNotification 无操作按钮时，正数 showTime 会倒计时，悬停会暂停；0 表示不自动关闭，canClose 决定是否显示关闭按钮。指定操作按钮后不再倒计时，也不另设关闭按钮，点击哪个按钮就返回对应结果。超时或关闭而未选操作时返回 None。"),
        new("Alert：窗口内需要回应的警示条", "在窗口顶部显示带遮罩的提示条，例如“连接已中断，请检查设备后确认”。与普通通知卡片不同，Alert 暂时禁用下层内容，同一窗口的多条 Alert 排队显示。默认按钮是“确定”，不按 showTime 自动消失，也不提供额外关闭按钮；宿主关闭时可返回 None。"),
        new("Modal：要求用户做决定的模态对话框", "适用于后续操作取决于用户选择的场景，例如覆盖同名文件前询问“覆盖还是保留？”。它显示为窗口内的对话框，而不是顶部警示条；默认提供“确定”，也可指定 YesNo 等按钮组合。它不会超时，点击遮罩也不会关闭；宿主关闭时可返回 None，不能当成用户同意。"),
        new("Snackbar：窗口底部的短时反馈条", "适合把反馈留在底部而不遮住顶部内容，例如“筛选条件已清除”。它在窗口底部居中显示等级图标和正文，不阻断操作。当前实现没有标题、关闭按钮或“撤销”等操作按钮；showTime 为 0 时仍按 3000 毫秒处理，结束后返回 None。"),
        new("按钮文字与业务结果：只在明确确认后继续", "OK、OKCancel、YesNo、YesNoCancel 决定可选结果。NotificationButtonText 的 OK、Cancel、Yes、No 只覆盖对应按钮的显示文字，空白时保留默认文字。示例把 Yes 显示为“覆盖”，但仍判断 MessageBoxResult.Yes；选“保留原文件”或未作选择都不会执行覆盖。",
            """
            var result = await notices.ShowAsync(NotificationType.Warning, "同名文件已存在。", "覆盖文件？",
                MessageBoxButton.YesNo, notification: NotificationKind.Modal,
                buttonText: new NotificationButtonText(Yes: "覆盖", No: "保留原文件"));
            if (result == MessageBoxResult.Yes) await SaveFileAsync();
            """)
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
