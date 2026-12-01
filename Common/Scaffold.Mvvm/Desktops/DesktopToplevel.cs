using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace Scaffold.Mvvm.Desktops;

public class DesktopToplevel : IDesktopToplevel, IDisposable {
    private Func<Window>? _getWindow;
    private Window? _window;
    private int _targetVersion;

    private bool _disposed;
    private Action? _cancelResize;

    public void Window(Func<Window> func) {
        ArgumentNullException.ThrowIfNull(func);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_getWindow != null || _window != null) Dispatcher.UIThread.VerifyAccess();
        DetachWindow();
        _getWindow = func;
        Interlocked.Increment(ref _targetVersion);
    }

    public void ChangeSize(Size size) {
        _ = ChangeSize(GetWindow(), size);
    }

    public void SetContent(Control content) => GetWindow().Content = content;

    public WindowDecorations SetDecorations(WindowDecorations decorations) {
        var window = GetWindow();
        var previous = window.WindowDecorations;
        window.WindowDecorations = decorations;
        return previous;
    }

    public async Task ChangeSizeAsync(Size size) {
        var version = Volatile.Read(ref _targetVersion);
        await Dispatcher.UIThread.InvokeAsync(() => ChangeSize(GetWindow(version), size));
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
        if (_window != null) return _window;
        var window = _getWindow?.Invoke() ?? throw new InvalidOperationException("请先调用 Window(window) 指定目标窗口。");
        window.Closing += OnWindowClosing;
        window.Closed += OnWindowClosed;
        window.Resized += OnWindowResized;
        window.PropertyChanged += OnWindowPropertyChanged;
        return _window = window;
    }

    private Window GetWindow(int version) => version == Volatile.Read(ref _targetVersion)
        ? GetWindow()
        : throw new InvalidOperationException("目标窗口已切换或关闭，无法执行原窗口的异步操作。");

    private async Task InvokeAsync(Action<Window> action) {
        var version = Volatile.Read(ref _targetVersion);
        await Dispatcher.UIThread.InvokeAsync(() => action(GetWindow(version)));
    }

    private Task ChangeSize(Window window, Size size) {
        if (!double.IsFinite(size.Width) || size.Width <= 0 ||
            !double.IsFinite(size.Height) || size.Height <= 0) {
            throw new ArgumentOutOfRangeException(nameof(size), size, "窗口宽度和高度必须为有限的正数。");
        }

        window.SizeToContent = SizeToContent.Manual;
        _cancelResize?.Invoke();
        var start = window.ClientSize;
        size = new Size(Math.Clamp(size.Width, window.MinWidth, window.MaxWidth),
            Math.Clamp(size.Height, window.MinHeight, window.MaxHeight));
        if (!window.IsVisible || window.WindowState != WindowState.Normal || start.Width <= 0 || start.Height <= 0) {
            window.Width = size.Width;
            window.Height = size.Height;
            return Task.CompletedTask;
        }

        var scale = window.DesktopScaling;
        var nativeBounds = Win32ResizeBounds.TryCreate(window);
        var frame = window.FrameSize ?? start;
        var initial = nativeBounds?.InitialBounds ?? new PixelRect(window.Position, PixelSize.FromSize(frame, scale));
        var area = (window.Screens.ScreenFromWindow(window) ?? window.Screens.Primary)?.WorkingArea;
        if (area is { Width: > 0, Height: > 0 } work) {
            var extraWidth = Math.Max(0, initial.Width - (int)Math.Round(start.Width * scale));
            var extraHeight = Math.Max(0, initial.Height - (int)Math.Round(start.Height * scale));
            size = new Size(Math.Min(size.Width, Math.Max(window.MinWidth, Math.Max(1, work.Width - extraWidth) / scale)),
                Math.Min(size.Height, Math.Max(window.MinHeight, Math.Max(1, work.Height - extraHeight) / scale)));
        }
        PixelRect BoundsFor(int dx, int dy) {
            var width = initial.Width + dx;
            var height = initial.Height + dy;
            var x = initial.X - dx / 2;
            var y = initial.Y - dy / 2;
            if (area is { Width: > 0, Height: > 0 } bounds) {
                x = Math.Clamp(x, bounds.X, Math.Max(bounds.X, bounds.Right - width));
                y = Math.Clamp(y, bounds.Y, Math.Max(bounds.Y, bounds.Bottom - height));
            }
            return new PixelRect(x, y, width, height);
        }
        if (start == size) {
            var position = BoundsFor(0, 0).Position;
            if (window.Position != position) window.Position = position;
            return Task.CompletedTask;
        }
        var targetWidthDelta = (int)Math.Round(size.Width * scale) - (int)Math.Round(start.Width * scale);
        var targetHeightDelta = (int)Math.Round(size.Height * scale) - (int)Math.Round(start.Height * scale);
        var resizeFrames = 0;
        var lastFrameMs = 0d;
        var longestGapMs = 0d;
        var distance = Math.Max(Math.Abs(size.Width - start.Width), Math.Abs(size.Height - start.Height));
        var resizeDurationMs = Math.Clamp(200 + distance * 0.2, 220, 400);
        const double maskDurationMs = 1400;
        var mask = WindowResizeMask.Attach(window);
        if (mask != null) {
            window.Classes.Add("resizing");
        }
        var resizeFinished = false;
        TimeSpan? firstFrame = null;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _cancelResize = Cancel;
        window.Closed += OnClosed;
        window.PropertyChanged += OnVisibilityChanged;
        window.RequestAnimationFrame(Tick);
        return completion.Task;

        void Tick(TimeSpan frameTime) {
            if (completion.Task.IsCompleted) return;
            if (!window.IsVisible || window.WindowState != WindowState.Normal) {
                Cancel();
                return;
            }
            firstFrame ??= frameTime;
            var elapsedMs = (frameTime - firstFrame.Value).TotalMilliseconds;
            if (!resizeFinished) {
                var progress = Math.Clamp(elapsedMs / resizeDurationMs, 0, 1);
                var eased = progress * progress * (3 - 2 * progress);
                var widthDelta = CenteredPixelDelta(targetWidthDelta, eased, progress >= 1);
                var heightDelta = CenteredPixelDelta(targetHeightDelta, eased, progress >= 1);
                var width = progress >= 1 ? size.Width : start.Width + widthDelta / scale;
                var height = progress >= 1 ? size.Height : start.Height + heightDelta / scale;
                var bounds = BoundsFor(widthDelta, heightDelta);
                if (nativeBounds != null && !nativeBounds.TryApply(bounds)) {
                    nativeBounds = null;
                }
                if (nativeBounds == null || progress >= 1) {
                    if (window.Width != width) window.Width = width;
                    if (window.Height != height) window.Height = height;
                    if (nativeBounds == null && window.Position != bounds.Position) window.Position = bounds.Position;
                }
                resizeFrames++;
                longestGapMs = Math.Max(longestGapMs, elapsedMs - lastFrameMs);
                lastFrameMs = elapsedMs;
                resizeFinished = progress >= 1;
                if (resizeFinished) System.Diagnostics.Debug.WriteLine($"[WindowResize] native={nativeBounds != null}, frames={resizeFrames}, elapsed={elapsedMs:F0}ms, longestGap={longestGapMs:F1}ms");
                if (resizeFinished && mask != null) window.Classes.Remove("resizing");
            }
            if (!resizeFinished || (mask != null && elapsedMs < maskDurationMs)) {
                window.RequestAnimationFrame(Tick);
                return;
            }
            Stop();
            completion.TrySetResult();
        }

        void OnClosed(object? sender, EventArgs args) => Cancel();

        void OnVisibilityChanged(object? sender, AvaloniaPropertyChangedEventArgs args) {
            if ((args.Property == Visual.IsVisibleProperty && !window.IsVisible) ||
                (args.Property == Avalonia.Controls.Window.WindowStateProperty && window.WindowState != WindowState.Normal)) Cancel();
        }

        void Cancel() {
            Stop();
            completion.TrySetCanceled();
        }

        void Stop() {
            if (mask != null) {
                window.Classes.Remove("resizing");
                mask.Detach();
            }
            window.PropertyChanged -= OnVisibilityChanged;
            window.Closed -= OnClosed;
            _cancelResize = null;
        }
    }

    private static int CenteredPixelDelta(int targetDelta, double eased, bool finished) =>
        finished ? targetDelta : 2 * (int)Math.Round((targetDelta / 2) * eased);

    private void SetDraggable(Window window, bool enable) {
        window.PointerPressed -= OnWindowPointerPressed;
        if (enable) {
            window.PointerPressed += OnWindowPointerPressed;
        }
    }

    private void DetachWindow() {
        _getWindow = null;
        _cancelResize?.Invoke();
        if (_window is not { } window) {
            return;
        }

        window.Closing -= OnWindowClosing;
        window.Closed -= OnWindowClosed;
        window.Resized -= OnWindowResized;
        window.PropertyChanged -= OnWindowPropertyChanged;
        window.PointerPressed -= OnWindowPointerPressed;
        _window = null;
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs args) {
        WindowClosing?.Invoke();
    }

    private void OnWindowClosed(object? sender, EventArgs args) {
        if (ReferenceEquals(sender, _window)) {
            Interlocked.Increment(ref _targetVersion);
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