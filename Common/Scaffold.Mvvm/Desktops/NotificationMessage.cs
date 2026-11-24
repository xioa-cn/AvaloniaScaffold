using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NotificationType = Avalonia.Controls.Notifications.NotificationType;
using Ursa.Controls;
using Ursa.Controls.OverlayShared;

namespace Scaffold.Mvvm.Desktops;

public class NotificationMessage : INotificationMessage {
    private static readonly ConditionalWeakTable<Window, SemaphoreSlim> AlertQueues = new();

    public NotificationKind Notification { get; }

    public NotificationMessage(NotificationKind notification) {
        Notification = notification;
    }

    public NotificationMessage() {
        Notification = NotificationKind.Message;
    }

    public async Task<MessageBoxResult> ShowAsync(NotificationType notificationType, string message, string title,
        MessageBoxButton? messageBoxButton = null, int showTime = 3000, bool canClose = true,
        NotificationKind? notification = null, NotificationButtonText? buttonText = null) {
        ArgumentOutOfRangeException.ThrowIfNegative(showTime);
        return await Dispatcher.UIThread.InvokeAsync(() => ShowCoreAsync(notification ?? Notification,
            notificationType, message, title, messageBoxButton, showTime, canClose, buttonText));
    }

    private static async Task<MessageBoxResult> ShowCoreAsync(NotificationKind kind, NotificationType type,
        string message, string title, MessageBoxButton? buttons, int milliseconds, bool canClose, NotificationButtonText? buttonText) {
        var desktop = Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        if (kind == NotificationKind.ToastNotification && desktop == null) return MessageBoxResult.None;
        var owner = desktop?.Windows.LastOrDefault(window =>
                        window is not DesktopToast && window.IsVisible && window.IsActive)
                    ?? desktop?.Windows.LastOrDefault(window => window is not DesktopToast && window.IsVisible) ??
                    desktop?.MainWindow
                    ?? throw new InvalidOperationException("消息提示需要一个已打开的桌面窗口。");
        var modal = kind is NotificationKind.Modal or NotificationKind.Alert;
        if (kind is NotificationKind.Message or NotificationKind.Snackbar) buttons = null;
        if (modal) buttons ??= MessageBoxButton.OK;
        var completion = new TaskCompletionSource<MessageBoxResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var compact = kind == NotificationKind.ToastNotification;
        var content = new StackPanel { Spacing = compact ? 3 : 10, Width = compact ? double.NaN : modal ? 320 : 260 };
        var dialog = kind == NotificationKind.Modal ? WithIcon(type, content, iconAlignment: VerticalAlignment.Top) : null;
        var toast = compact ? new StackPanel { Spacing = content.Spacing, Children = { WithIcon(type, content, compact: true) } } : null;
        if (!string.IsNullOrWhiteSpace(title))
            content.Children.Add(new TextBlock
                { Text = title, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        if (buttons.HasValue) {
            var actions = new StackPanel {
                Orientation = Orientation.Horizontal, Spacing = compact ? 6 : 8, Margin = new Thickness(0, compact ? 4 : 8, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Right
            };

            void AddAction(MessageBoxResult result, string? label, string defaultLabel) {
                var button = new Button { Content = string.IsNullOrWhiteSpace(label) ? defaultLabel : label };
                button.Bind(Button.ForegroundProperty, new DynamicResourceExtension("ScaffoldOnSurfaceBrush"));
                if (compact) {
                    button.MinHeight = 24;
                    button.Padding = new Thickness(9, 2);
                    button.FontSize = 12;
                }
                button.Click += async (_, _) => {
                    if (!completion.TrySetResult(result)) return;
                    if (dialog != null && button.FindAncestorOfType<OverlayFeedbackElement>() is { } frame) {
                        await NotificationEntrance.ExitAsync(dialog, vertical: 12);
                        if (TopLevel.GetTopLevel(frame) != null) frame.Close();
                    }
                };
                actions.Children.Add(button);
            }

            if (buttons is MessageBoxButton.OK or MessageBoxButton.OKCancel) AddAction(MessageBoxResult.OK, buttonText?.OK, "确定");
            else {
                AddAction(MessageBoxResult.Yes, buttonText?.Yes, "是");
                AddAction(MessageBoxResult.No, buttonText?.No, "否");
            }

            if (buttons is MessageBoxButton.OKCancel or MessageBoxButton.YesNoCancel)
                AddAction(MessageBoxResult.Cancel, buttonText?.Cancel, "取消");
            if (kind == NotificationKind.Alert)
                return await ShowAlertAsync(owner, type, content, actions, completion);
            (toast ?? content).Children.Add(actions);
        }

        if (dialog != null) {
            NotificationEntrance.Prepare(dialog, 0, 12);
            dialog.Margin = new Thickness(24, 24, 24, 20);
            var host = owner.GetVisualDescendants().OfType<OverlayDialogHost>()
                .Where(candidate => candidate.IsEffectivelyVisible &&
                                    !candidate.Classes.Contains("notification-temporary-host"))
                .OrderByDescending(candidate => candidate.ZIndex).FirstOrDefault();
            AdornerLayer? layer = null;
            if (string.IsNullOrWhiteSpace(host?.HostId) || desktop!.Windows
                    .SelectMany(window => window.GetVisualDescendants())
                    .OfType<OverlayDialogHost>().Any(other => other != host && other.HostId == host.HostId)) {
                var surface = owner.Presenter ?? (Visual)owner;
                layer = AdornerLayer.GetAdornerLayer(surface)
                        ?? throw new InvalidOperationException("当前窗口没有可承载模态提示的覆盖层。");
                host = new OverlayDialogHost { HostId = Guid.NewGuid().ToString("N"), ZIndex = int.MaxValue };
                host.Classes.Add("notification-temporary-host");
                AdornerLayer.SetAdornedElement(host, surface);
                layer.Children.Add(host);
                owner.UpdateLayout();
            }

            using var closed = new CancellationTokenSource();
            void CancelDialog(object? sender, EventArgs args) => closed.Cancel();
            owner.Closed += CancelDialog;
            try {
                await OverlayDialog.ShowCustomAsync<object>(dialog, null, host.HostId,
                    new OverlayDialogOptions { CanLightDismiss = false, IsCloseButtonVisible = false }, closed.Token);
            }
            catch (OperationCanceledException) when (closed.IsCancellationRequested) {
                return MessageBoxResult.None;
            }
            finally {
                owner.Closed -= CancelDialog;
                if (layer != null) {
                    layer.Children.Remove(host);
                    AdornerLayer.SetAdornedElement(host, null);
                }
            }

            return completion.Task.IsCompletedSuccessfully ? completion.Task.Result : MessageBoxResult.None;
        }

        var duration = buttons.HasValue ? TimeSpan.Zero : TimeSpan.FromMilliseconds(milliseconds);
        if (toast != null)
            return await DesktopToast.PresentAsync(owner, toast, type, completion, duration,
                canClose && !buttons.HasValue);
        if (kind is NotificationKind.Message or NotificationKind.Snackbar) return await ShowLightweightAsync(owner, message, type, milliseconds, kind);
        if (kind is not (NotificationKind.TNotification or NotificationKind.BNotification)) throw new ArgumentOutOfRangeException(nameof(kind));
        content.Width = double.NaN;
        return await CornerNotification.ShowAsync(owner, kind, type, content, duration, canClose && !buttons.HasValue, completion);
    }

    private static async Task<MessageBoxResult> ShowAlertAsync(Window owner, NotificationType type, StackPanel text,
        StackPanel actions, TaskCompletionSource<MessageBoxResult> completion) {
        var queue = AlertQueues.GetValue(owner, _ => new SemaphoreSlim(1));
        using var closed = new CancellationTokenSource();
        void OnClosed(object? sender, EventArgs args) { closed.Cancel(); completion.TrySetResult(MessageBoxResult.None); }
        owner.Closed += OnClosed;
        try {
            await queue.WaitAsync(closed.Token);
            try {
                var surface = owner.Presenter ?? throw new InvalidOperationException("窗口内容尚未就绪。");
                var layer = AdornerLayer.GetAdornerLayer(surface) ?? throw new InvalidOperationException("当前窗口没有覆盖层。");
                var previousFocus = owner.FocusManager?.GetFocusedElement();
                var enabled = surface.IsEnabled;
                text.Width = double.NaN;
                text.Spacing = 3;
                var body = WithIcon(type, text);
                var layout = new Grid { RowSpacing = 8, RowDefinitions = new RowDefinitions("Auto,Auto") };
                layout.Children.Add(body);
                Grid.SetRow(actions, 1);
                layout.Children.Add(actions);
                actions.Margin = default;
                var strip = new Border { Child = layout, Padding = new Thickness(18, 12), CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(16), VerticalAlignment = VerticalAlignment.Top, MaxWidth = 800,
                    BorderThickness = new Thickness(4, 0, 0, 0) };
                strip.Bind(Border.BackgroundProperty, new DynamicResourceExtension("ScaffoldSurfaceContainerLowBrush"));
                strip.Bind(Border.BorderBrushProperty, new DynamicResourceExtension($"NotificationCard{type}IconForeground"));
                var overlay = new Grid { Background = new SolidColorBrush(Color.FromArgb(55, 0, 0, 0)), Children = { strip } };
                NotificationEntrance.Prepare(strip, 0, -32);
                KeyboardNavigation.SetTabNavigation(overlay, KeyboardNavigationMode.Cycle);
                AdornerLayer.SetAdornedElement(overlay, surface);
                layer.Children.Add(overlay);
                try {
                    surface.SetCurrentValue(InputElement.IsEnabledProperty, false);
                    actions.Children.OfType<Button>().First().Focus();
                    var answer = await completion.Task;
                    if (!closed.IsCancellationRequested) await NotificationEntrance.ExitAsync(strip, vertical: -32);
                    return answer;
                } finally {
                    layer.Children.Remove(overlay);
                    AdornerLayer.SetAdornedElement(overlay, null);
                    surface.SetCurrentValue(InputElement.IsEnabledProperty, enabled);
                    if (!closed.IsCancellationRequested) previousFocus?.Focus();
                }
            } finally { queue.Release(); }
        } catch (OperationCanceledException) when (closed.IsCancellationRequested) { return MessageBoxResult.None; }
        finally { owner.Closed -= OnClosed; }
    }

    private static Grid WithIcon(NotificationType type, Control content, bool compact = false, VerticalAlignment iconAlignment = VerticalAlignment.Center) {
        var panel = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = compact ? 8 : 12 };
        var icon = new PathIcon { Width = compact ? 16 : 20, Height = compact ? 16 : 20, VerticalAlignment = iconAlignment };
        icon.Bind(PathIcon.DataProperty, new DynamicResourceExtension($"NotificationCard{type}IconPathData"));
        icon.Bind(TemplatedControl.ForegroundProperty, new DynamicResourceExtension($"NotificationCard{type}IconForeground"));
        panel.Children.Add(icon);
        Grid.SetColumn(content, 1);
        panel.Children.Add(content);
        return panel;
    }

    private static async Task<MessageBoxResult> ShowLightweightAsync(Window owner, string message, NotificationType type,
        int milliseconds, NotificationKind kind) {
        var surface = owner.Presenter ?? (Visual)owner;
        var layer = AdornerLayer.GetAdornerLayer(surface) ?? throw new InvalidOperationException("当前窗口没有覆盖层。");
        var text = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 };
        bool top = kind == NotificationKind.Message;
        text.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension(top ? "ScaffoldOnSurfaceBrush" : "ScaffoldSurfaceBrush"));
        var bar = new Border {
            Padding = new Thickness(16, 10), CornerRadius = new CornerRadius(top ? 24 : 8), Margin = new Thickness(16),
            VerticalAlignment = top ? VerticalAlignment.Top : VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center,
            Child = WithIcon(type, text)
        };
        bar.Bind(Border.BackgroundProperty, new DynamicResourceExtension(top ? "ScaffoldSurfaceContainerHighBrush" : "ScaffoldOnSurfaceBrush"));
        var stack = layer.Children.OfType<LightMessageStack>().FirstOrDefault(item => item.Kind == kind);
        if (stack == null) {
            stack = new LightMessageStack(kind) { IsHitTestVisible = false, Margin = new Thickness(16), VerticalAlignment = bar.VerticalAlignment };
            AdornerLayer.SetAdornedElement(stack, surface);
            layer.Children.Add(stack);
        }
        bar.Margin = default;
        var direction = top ? -24 : 24;
        NotificationEntrance.Prepare(bar, 0, direction);
        var spacing = top ? new Thickness(0, 0, 0, 6) : new Thickness(0, 6, 0, 0);
        var slot = new Border { Padding = spacing, Child = bar };
        stack.Children.Add(slot);
        using var closed = new CancellationTokenSource();
        void Dismiss(object? sender, EventArgs args) => closed.Cancel();
        owner.Closed += Dismiss;
        try {
            await Task.Delay(milliseconds == 0 ? 3000 : milliseconds, closed.Token);
            var height = slot.Bounds.Height;
            bar.Height = bar.Bounds.Height;
            await NotificationEntrance.ExitAsync(bar, remaining => {
                slot.Height = height * remaining;
                slot.Padding = spacing * remaining;
            }, direction);
        }
        catch (OperationCanceledException) when (closed.IsCancellationRequested) {
        }
        finally {
            owner.Closed -= Dismiss;
            stack.Children.Remove(slot);
            if (stack.Children.Count == 0) {
                layer.Children.Remove(stack);
                AdornerLayer.SetAdornedElement(stack, null);
            }
        }

        return MessageBoxResult.None;
    }

    private sealed class LightMessageStack(NotificationKind kind) : StackPanel {
        public NotificationKind Kind { get; } = kind;
    }
}