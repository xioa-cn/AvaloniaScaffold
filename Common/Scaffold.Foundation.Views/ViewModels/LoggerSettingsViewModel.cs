using Microsoft.Extensions.DependencyInjection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Scaffold.Authorization.Utils;
using Scaffold.Logger.NLogs;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Mvvm;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class LoggerSettingsViewModel : ViewModelBase {
    [ObservableProperty] private string _logDirectory = "logs";
    [ObservableProperty] private string _minimumLevel = "Info";
    [ObservableProperty] private string _archiveSize = "10";
    [ObservableProperty] private string _retainDays = "30";
    [ObservableProperty] private string? _status;
    public IReadOnlyList<string> Levels => FileLogSettings.Levels;

    [ScaffoldConstructor(ServiceKeyed = nameof(LoggerSettingsViewModel), ServiceType = typeof(LoggerSettingsViewModel),
        ServiceLifetime = ServiceLifetime.Transient)]
    public LoggerSettingsViewModel() {
        Reload();
    }

    [RelayCommand]
    private void Reload() {
        if (!Online.Shared.IsSuperuser) return;
        try {
            var settings = FileLogSettings.Load();
            LogDirectory = settings.Directory;
            MinimumLevel = settings.MinimumLevel;
            ArchiveSize = settings.ArchiveMiB.ToString();
            RetainDays = settings.RetainDays.ToString();
            Status = null;
        } catch (Exception error) when (IsConfigurationError(error)) {
            Status = $"读取配置失败：{error.Message}";
        }
    }

    [RelayCommand]
    private void Save() {
        if (!Online.Shared.IsSuperuser) return;
        if (!int.TryParse(ArchiveSize, out var size) || size is < 1 or > 1024) { Status = "单个文件大小须为 1–1024 MiB 的整数。"; return; }
        if (!int.TryParse(RetainDays, out var days) || days is < 1 or > 3650) { Status = "保留时间须为 1–3650 天的整数。"; return; }
        try {
            new FileLogSettings(LogDirectory.Trim(), MinimumLevel, size, days).Save();
            Status = "已保存，下次启动应用时生效。";
        } catch (Exception error) when (IsConfigurationError(error)) { Status = $"保存失败：{error.Message}"; }
    }

    private static bool IsConfigurationError(Exception error) => error is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException or NotSupportedException;
}