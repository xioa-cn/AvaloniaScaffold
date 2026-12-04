using Avalonia.Threading;

namespace Scaffold.Mvvm.Mvvm;

/// <summary>以 MVVM Light 的调用方式，将同步 UI 更新派发到 Avalonia 主线程。</summary>
public static class DispatcherHelper {
    private static Dispatcher? _dispatcher;

    /// <summary>已绑定的 UI 调度器；初始化前或重置后为 null。</summary>
    public static Dispatcher? UIDispatcher => Volatile.Read(ref _dispatcher);

    /// <summary>在 Avalonia 平台就绪后的 UI 线程调用；重复初始化不会创建新的调度器。</summary>
    public static void Initialize() {
        var dispatcher = Dispatcher.UIThread;
        dispatcher.VerifyAccess();
        Volatile.Write(ref _dispatcher, dispatcher);
    }

    /// <summary>已在 UI 线程则立即执行，否则投递后返回；传入 null 时不做任何操作。</summary>
    public static void CheckBeginInvokeOnUI(Action? action) {
        if (action is null) return;
        var dispatcher = GetDispatcher();
        if (dispatcher.CheckAccess()) action();
        else dispatcher.Post(action);
    }

    /// <summary>始终排入 UI 队列，即使调用者已在 UI 线程。等待返回的操作可观察同步委托的完成或异常。</summary>
    public static DispatcherOperation RunAsync(Action action) {
        ArgumentNullException.ThrowIfNull(action);
        return GetDispatcher().InvokeAsync(action);
    }

    /// <summary>解除当前绑定，不关闭 Avalonia 调度器，也不撤销已经投递的操作。</summary>
    public static void Reset() => Volatile.Write(ref _dispatcher, null);

    private static Dispatcher GetDispatcher() => UIDispatcher ?? throw new InvalidOperationException(
        "UI 调度器尚未初始化，请在 Avalonia 的 AfterSetup 阶段从 UI 线程调用 DispatcherHelper.Initialize()。");
}
