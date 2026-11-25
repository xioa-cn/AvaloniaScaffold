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
    [ObservableProperty] private bool _dailyNumberedFiles;
    [ObservableProperty] private bool _splitByLevel;
    [ObservableProperty] private bool _separateErrors;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(FormatHint)), NotifyPropertyChangedFor(nameof(FormatExample))]
    private int _formatIndex = 1;
    public string FormatHint => FormatIndex switch {
        0 => LangSource.Instance.Logger_SimpleHint,
        2 => LangSource.Instance.Logger_JsonHint,
        _ => LangSource.Instance.Logger_DetailedHint
    };
    public string FormatExample => FormatIndex switch {
        0 => $"2026-11-25 10:28:11.3680 [WARN] {LangSource.Instance.Logger_SampleMessage}",
        2 => $$$"""{"timestamp":"2026-11-25T10:28:11.3680000+08:00","level":"WARN","category":"Devices.Reader","message":"{{{LangSource.Instance.Logger_SampleMessage}}}","properties":{"DeviceId":"D42"}}""",
        _ => $"2026-11-25 10:28:11.3680 [WARN] Devices.Reader | {LangSource.Instance.Logger_SampleMessage}"
    };
    [ObservableProperty] private string _moduleRules = "";
    [ObservableProperty] private bool _asyncWrites;
    [ObservableProperty] private string _queueLimit = "10000";
    [ObservableProperty] private bool _discardOnOverflow;
    private static readonly string[] FormatKeys = ["Simple", "Detailed", "Json"];
    [ObservableProperty] private string _archiveSize = "10";
    [ObservableProperty] private string _retainDays = "30";
    private Func<LangSource, string>? _statusMessage;
    public string? Status => _statusMessage?.Invoke(LangSource.Instance);
    internal void SetStatus(Func<LangSource, string>? message) {
        _statusMessage = message;
        OnPropertyChanged(nameof(Status));
    }

    internal void RefreshTranslations() {
        OnPropertyChanged(nameof(FormatHint));
        OnPropertyChanged(nameof(FormatExample));
        OnPropertyChanged(nameof(Status));
    }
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
            DailyNumberedFiles = settings.DailyNumberedFiles;
            SplitByLevel = settings.SplitByLevel;
            SeparateErrors = settings.SeparateErrors;
            FormatIndex = Array.IndexOf(FormatKeys, settings.Format);
            ModuleRules = string.Join(Environment.NewLine, settings.ModuleLevels.Select(pair => $"{pair.Key}={pair.Value}"));
            AsyncWrites = settings.AsyncWrites;
            QueueLimit = settings.QueueLimit.ToString();
            DiscardOnOverflow = settings.DiscardOnOverflow;
            ArchiveSize = settings.ArchiveMiB.ToString();
            RetainDays = settings.RetainDays.ToString();
            SetStatus(null);
        } catch (Exception error) when (IsConfigurationError(error)) {
            SetStatus(lang => string.Format(lang.Logger_LoadFailed, error.Message));
        }
    }

    [RelayCommand]
    private void Save() {
        if (!Online.Shared.IsSuperuser) return;
        if (!int.TryParse(ArchiveSize, out var size) || size is < 1 or > 1024) { SetStatus(lang => lang.Logger_InvalidSize); return; }
        if (!int.TryParse(RetainDays, out var days) || days is < 1 or > 3650) { SetStatus(lang => lang.Logger_InvalidDays); return; }
        try {
            if (!int.TryParse(QueueLimit, out var capacity) || capacity is < 1 or > 1000000) { SetStatus(lang => lang.Logger_InvalidCapacity); return; }
            if (FormatIndex < 0 || FormatIndex >= FormatKeys.Length) { SetStatus(lang => lang.Logger_SelectFormat); return; }
            new FileLogSettings(LogDirectory.Trim(), MinimumLevel, size, days, DailyNumberedFiles) {
                SplitByLevel = DailyNumberedFiles && SplitByLevel,
                Format = FormatKeys[FormatIndex], SeparateErrors = SeparateErrors, ModuleLevels = FileLogSettings.ParseRules(ModuleRules),
                AsyncWrites = AsyncWrites, QueueLimit = capacity, DiscardOnOverflow = DiscardOnOverflow
            }.Save();
            SetStatus(lang => lang.Logger_Saved);
        } catch (Exception error) when (IsConfigurationError(error)) { SetStatus(lang => string.Format(lang.Logger_SaveFailed, error.Message)); }
    }

    private static bool IsConfigurationError(Exception error) => error is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException or NotSupportedException;
}