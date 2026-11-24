using Avalonia.Controls.Notifications;
using Ursa.Controls;

namespace Scaffold.Mvvm.Desktops;

public enum NotificationKind {
    /// <summary>
    /// ** 全局轻提示**：顶部 / 中部短文本，自动消失，不阻断操作
    /// </summary>
    Message,

    /// <summary>
    /// **通知框**：右上角顶部悬浮通知，可带标题、按钮，
    /// </summary>
    TNotification,

    /// <summary>
    /// **通知框**：右上角底部悬浮通知，可带标题、按钮， 
    /// </summary>
    BNotification,

    /// <summary>
    /// 系统桌面通知 **通知框**：右上角悬浮通知，可带标题、按钮
    /// </summary>
    ToastNotification,

    /// <summary>
    /// **警告提示（内嵌）**：页面内固定提示块，常驻展示重要提醒
    /// </summary>
    Alert,

    /// <summary>
    /// **对话框**：强阻断，需要用户确认 / 取消
    /// </summary>
    Modal,

    /// <summary>
    /// **Material Design 规范组件，默认在【页面底部】弹出**
    /// </summary>
    Snackbar,
}

public sealed record NotificationButtonText(string? OK = null, string? Cancel = null, string? Yes = null, string? No = null);

public interface INotificationMessage {
    public NotificationKind Notification { get; }

    /// <summary>
    /// 消息提示 不同类型的提示 按钮和显示时间和是否可关闭是不同的 某种是不支持的
    /// </summary>
    /// <param name="notificationType">信息等级</param>
    /// <param name="message">消息</param>
    /// <param name="title">头</param>
    /// <param name="messageBoxButton">按钮类型</param>
    /// <param name="showTime">显示时间</param>
    /// <param name="canClose">是都可关闭</param>
    /// <param name="notification">消息类型 如果是空直接调用 Notification属性值</param>
    /// <param name="buttonText">覆盖所选按钮的显示文字；未指定或仅含空白时使用默认文字，不改变返回值。</param>
    /// <returns></returns>
    Task<MessageBoxResult> ShowAsync(NotificationType notificationType, string message, string title,
        MessageBoxButton? messageBoxButton = null, int showTime = 3000, bool canClose = true,
        NotificationKind? notification = null, NotificationButtonText? buttonText = null);
}