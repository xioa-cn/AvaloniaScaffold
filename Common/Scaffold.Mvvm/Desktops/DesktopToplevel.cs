using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace Scaffold.Mvvm.Desktops;

public class DesktopToplevel : IDesktopToplevel, IDisposable {
    private Window? _window;
    private bool _disposed;

    public Window Window(Window window) {
        Dispatcher.UIThread.VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(window);
        if (ReferenceEquals(_window, window)) {
            return window;
        }

        DetachWindow();
        Volatile.Write(ref _window, window);
        window.Closing += OnWindowClosing;
        window.Closed += OnWindowClosed;
        window.Resized += OnWindowResized;
        window.PropertyChanged += OnWindowPropertyChanged;
        return window;
    }

    public void ChangeSize(Size size) {
        ChangeSize(GetWindow(), size);
    }

    public Task ChangeSizeAsync(Size size) {
        return InvokeAsync(window => ChangeSize(window, size));
    }

    public void SetWindowState(WindowState state) {
        GetWindow().WindowState = state;
    }

    public Task SetWindowStateAsync(WindowState state) {
        return InvokeAsync(window => window.WindowState = state);
    }

    public void Close() {
        GetWindow().Close();
    }

    public Task CloseAsync() {
        return InvokeAsync(window => window.Close());
    }

    public Size GetCurrentSize() {
        return GetWindow().ClientSize;
    }

    public PixelPoint GetCurrentPosition() {
        return GetWindow().Position;
    }

    public WindowState GetCurrentState() {
        return GetWindow().WindowState;
    }

    public void SetTopmost(bool isTopmost) {
        GetWindow().Topmost = isTopmost;
    }

    public Task SetTopmostAsync(bool isTopmost) {
        return InvokeAsync(window => window.Topmost = isTopmost);
    }

    public void SetDraggable(bool enable) {
        SetDraggable(GetWindow(), enable);
    }

    public Task SetDraggableAsync(bool enable) {
        return InvokeAsync(window => SetDraggable(window, enable));
    }

    public void SetShowInTaskbar(bool show) {
        GetWindow().ShowInTaskbar = show;
    }

    public void SetIsHitTestVisible(bool hitTest) {
        GetWindow().IsHitTestVisible = hitTest;
    }

    public event Action? WindowClosing;
    public event Action? WindowResized;
    public event Action? WindowStateChanged;

    public void Dispose() {
        Dispatcher.UIThread.VerifyAccess();
        if (_disposed) {
            return;
        }

        _disposed = true;
        DetachWindow();
        WindowClosing = null;
        WindowResized = null;
        WindowStateChanged = null;
    }

    private Window GetWindow() {
        Dispatcher.UIThread.VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _window ?? throw new InvalidOperationException("请先调用 Window(window) 指定目标窗口。");
    }

    private async Task InvokeAsync(Action<Window> action) {
        var target = Volatile.Read(ref _window)
                     ?? throw new InvalidOperationException("请先调用 Window(window) 指定目标窗口。");
        await Dispatcher.UIThread.InvokeAsync(() => {
            var current = GetWindow();
            if (!ReferenceEquals(current, target)) {
                throw new InvalidOperationException("目标窗口已切换，无法执行原窗口的异步操作。");
            }

            action(target);
        });
    }

    private static void ChangeSize(Window window, Size size) {
        if (!double.IsFinite(size.Width) || size.Width <= 0 ||
            !double.IsFinite(size.Height) || size.Height <= 0) {
            throw new ArgumentOutOfRangeException(nameof(size), size, "窗口宽度和高度必须为有限的正数。");
        }

        window.SizeToContent = SizeToContent.Manual;
        window.Width = size.Width;
        window.Height = size.Height;
    }

    private void SetDraggable(Window window, bool enable) {
        window.PointerPressed -= OnWindowPointerPressed;
        if (enable) {
            window.PointerPressed += OnWindowPointerPressed;
        }
    }

    private void DetachWindow() {
        if (_window is not { } window) {
            return;
        }

        window.Closing -= OnWindowClosing;
        window.Closed -= OnWindowClosed;
        window.Resized -= OnWindowResized;
        window.PropertyChanged -= OnWindowPropertyChanged;
        window.PointerPressed -= OnWindowPointerPressed;
        Volatile.Write(ref _window, null);
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs args) {
        WindowClosing?.Invoke();
    }

    private void OnWindowClosed(object? sender, EventArgs args) {
        if (ReferenceEquals(sender, _window)) {
            DetachWindow();
        }
    }

    private void OnWindowResized(object? sender, WindowResizedEventArgs args) {
        WindowResized?.Invoke();
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs args) {
        if (args.Property == Avalonia.Controls.Window.WindowStateProperty) {
            WindowStateChanged?.Invoke();
        }
    }

    private void OnWindowPointerPressed(object? sender, PointerPressedEventArgs args) {
        if (sender is Window window && ReferenceEquals(window, _window) && !args.Handled &&
            args.GetCurrentPoint(window).Properties.IsLeftButtonPressed && args.ClickCount == 1) {
            window.BeginMoveDrag(args);
            args.Handled = true;
        }
    }
}