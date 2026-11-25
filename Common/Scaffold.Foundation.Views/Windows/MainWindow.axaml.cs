using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Controls.Notifications;
using Scaffold.Authorization.Utils;
using Scaffold.Logger.Cmd;
using Scaffold.Mvvm.Desktops;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<MainViewModel>("Main")]
public partial class MainWindow : Window {
    private const int DwmCloak = 13;
    private nint _cloakedWindow;
    private bool _openingLogConsole;

    [ScaffoldConstructor(ServiceType = typeof(Window),ServiceKeyed = nameof(MainWindow))]
    public MainWindow() {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnLogConsoleShortcut, RoutingStrategies.Tunnel, handledEventsToo: true);
        if (OperatingSystem.IsWindows() && !Design.IsDesignMode && TryGetPlatformHandle()?.Handle is nint handle && handle != 0) {
            int cloak = 1;
            if (DwmSetWindowAttribute(handle, DwmCloak, ref cloak, sizeof(int)) == 0) {
                _cloakedWindow = handle;
                Opened += RevealAfterFirstFrame;
                Closed += (_, _) => _cloakedWindow = 0;
            }
        }
    }

    private async void OnLogConsoleShortcut(object? sender, KeyEventArgs args) {
        if (args.Key != Key.D || args.KeyModifiers != KeyModifiers.Control || !Online.Shared.IsSuperuser) return;
        args.Handled = true;
        if (_openingLogConsole) return;
        _openingLogConsole = true;
        try {
            if (!await Task.Run(CheckDebugger.OpenConsole))
                await new NotificationMessage().ShowAsync(NotificationType.Warning, "未找到可用的日志终端。", "日志窗口");
        } catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException) {
            await new NotificationMessage().ShowAsync(NotificationType.Error, ex.Message, "日志窗口打开失败");
        } finally {
            _openingLogConsole = false;
        }
    }

    private async void RevealAfterFirstFrame(object? sender, EventArgs args) {
        Opened -= RevealAfterFirstFrame;
        try {
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);
            if (_cloakedWindow != 0 && ElementComposition.GetElementVisual(this)?.Compositor is { } compositor) {
                await compositor.RequestCompositionBatchCommitAsync().Rendered.WaitAsync(TimeSpan.FromSeconds(2));
            }
        } catch (Exception error) {
            Trace.TraceWarning("Startup frame unavailable: {0}", error.Message);
        } finally {
            if (_cloakedWindow != 0) {
                int cloak = 0;
                DwmSetWindowAttribute(_cloakedWindow, DwmCloak, ref cloak, sizeof(int));
                _cloakedWindow = 0;
            }
        }
    }

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}