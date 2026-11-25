using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Scaffold.Authorization.Utils;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Foundation.Views.ViewModels;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Foundation.Views.Windows;

[Component]
[ScaffoldView<LoggerSettingsViewModel>(nameof(LoggerSettingsViewModel))]
[PageRouter<Control, LoggerSettingsPage>(Target = nameof(LoggerSettingsPage),
    ContainerName = ScaffoldFoundationViewsCfg.Module,
    ServiceKey = nameof(LoggerSettingsPage))]
public partial class LoggerSettingsPage : UserControl {
    [ScaffoldConstructor(ServiceKeyed = nameof(LoggerSettingsPage), ServiceType = typeof(Control),
        ServiceLifetime = ServiceLifetime.Transient)]
    public LoggerSettingsPage() {
        InitializeComponent();
        IsVisible = false;
        AttachedToVisualTree += (_, _) => { Online.Shared.UserChanged += SyncAccess; SyncAccess(); };
        DetachedFromVisualTree += (_, _) => { Online.Shared.UserChanged -= SyncAccess; IsVisible = false; };
    }

    private async void OnChooseDirectory(object? sender, RoutedEventArgs args) {
        if (!Online.Shared.IsSuperuser || DataContext is not LoggerSettingsViewModel vm) return;
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanPickFolder: true } storage) {
            vm.Status = "当前环境不支持选择文件夹，请手动输入日志目录。";
            return;
        }
        try {
            var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "选择日志目录", AllowMultiple = false });
            using var folder = folders.FirstOrDefault();
            if (folder == null || !Online.Shared.IsSuperuser || DataContext != vm) return;
            if (folder.TryGetLocalPath() is { } path) { vm.LogDirectory = path; vm.Status = null; }
            else vm.Status = "请选择本地文件夹。";
        } catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException) {
            vm.Status = $"无法打开文件夹选择器：{error.Message}";
        }
    }

    private void SyncAccess() {
        if (!Dispatcher.UIThread.CheckAccess()) { Dispatcher.UIThread.Post(SyncAccess); return; }
        IsVisible = Online.Shared.IsSuperuser;
    }
}