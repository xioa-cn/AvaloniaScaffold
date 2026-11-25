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
        AttachedToVisualTree += (_, _) => {
            LangSource.Instance.PropertyChanged += OnTranslationChanged;
            (DataContext as LoggerSettingsViewModel)?.RefreshTranslations();
            Online.Shared.UserChanged += SyncAccess;
            SyncAccess();
        };
        DetachedFromVisualTree += (_, _) => {
            LangSource.Instance.PropertyChanged -= OnTranslationChanged;
            Online.Shared.UserChanged -= SyncAccess;
            IsVisible = false;
        };
    }

    private async void OnChooseDirectory(object? sender, RoutedEventArgs args) {
        if (!Online.Shared.IsSuperuser || DataContext is not LoggerSettingsViewModel vm) return;
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanPickFolder: true } storage) {
            vm.SetStatus(lang => lang.Logger_NoPicker);
            return;
        }

        try {
            var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
                { Title = LangSource.Instance.Logger_SelectFolder, AllowMultiple = false });
            using var folder = folders.FirstOrDefault();
            if (folder == null || !Online.Shared.IsSuperuser || DataContext != vm) return;
            if (folder.TryGetLocalPath() is { } path) {
                vm.LogDirectory = path;
                vm.SetStatus(null);
            }
            else vm.SetStatus(lang => lang.Logger_LocalOnly);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException
                                          or NotSupportedException) {
            vm.SetStatus(lang => string.Format(lang.Logger_PickerFailed, error.Message));
        }
    }

    private void OnTranslationChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args) {
        if (args.PropertyName?.StartsWith("Logger_", StringComparison.Ordinal) == true)
            (DataContext as LoggerSettingsViewModel)?.RefreshTranslations();
    }

    private void SyncAccess() {
        if (!Dispatcher.UIThread.CheckAccess()) {
            Dispatcher.UIThread.Post(SyncAccess);
            return;
        }

        IsVisible = Online.Shared.IsSuperuser;
    }
}