using Avalonia.Controls.Notifications;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Desktops;
using Scaffold.Mvvm.Mvvm;
using Ursa.Controls;

namespace Scaffold.Foundation.Views.ViewModels;

[Component]
public partial class NotificationsPageViewModel : ViewModelBase, IAutomaticGeneration {
    [Inject, FromContainer] private readonly INotificationMessage _notifications;
    public NotificationKind[] Kinds { get; } = Enum.GetValues<NotificationKind>();
    public NotificationType[] Levels { get; } = Enum.GetValues<NotificationType>();
    public MessageBoxButton[] ButtonOptions { get; } = Enum.GetValues<MessageBoxButton>();
    [ObservableProperty] public partial MessageBoxButton SelectedButtons { get; set; } = MessageBoxButton.OK;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ButtonsOptional), nameof(ShowButtonOptions))] public partial NotificationKind Kind { get; set; } = NotificationKind.Message;
    public bool ButtonsOptional => Kind is NotificationKind.TNotification or NotificationKind.BNotification or NotificationKind.ToastNotification;
    public bool ShowButtonOptions => Kind is NotificationKind.Alert or NotificationKind.Modal || ButtonsOptional && WithButtons;
    [ObservableProperty] public partial NotificationType Level { get; set; } = NotificationType.Information;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(PreviewCommand))]
    public partial string Message { get; set; } = string.Empty;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowButtonOptions))] public partial bool WithButtons { get; set; }
    [ObservableProperty] public partial string Result { get; set; } = "—";

    [InjectionConstructor]
    [ScaffoldConstructor(ServiceKeyed = nameof(NotificationsPageViewModel), ServiceLifetime = ServiceLifetime.Transient)]
    public partial NotificationsPageViewModel();

    public void ConstructionInitialization() => Message = LangSource.Instance.NotificationDemo_Sample;

    private bool _awaitingAnswer;
    private long _latestPreview;
    private bool CanPreview => !_awaitingAnswer && !string.IsNullOrWhiteSpace(Message);

    [RelayCommand(CanExecute = nameof(CanPreview), AllowConcurrentExecutions = true)]
    private async Task PreviewAsync() {
        var preview = ++_latestPreview;
        var needsAnswer = ShowButtonOptions;
        if (needsAnswer) { _awaitingAnswer = true; PreviewCommand.NotifyCanExecuteChanged(); }
        Result = needsAnswer ? "…" : "—";
        try {
            var lang = LangSource.Instance;
            var result = await _notifications.ShowAsync(Level, Message, lang.MainPage_Settings_Notifications,
                needsAnswer ? SelectedButtons : null, notification: Kind, buttonText: needsAnswer ? new NotificationButtonText(
                    OK: lang.NotificationButtons_OK, Cancel: lang.NotificationButtons_Cancel,
                    Yes: lang.NotificationButtons_Yes, No: lang.NotificationButtons_No) : null);
            if (needsAnswer && preview == _latestPreview) Result = result.ToString();
        } catch (InvalidOperationException error) { if (preview == _latestPreview) Result = error.Message; }
        finally { if (needsAnswer) { _awaitingAnswer = false; PreviewCommand.NotifyCanExecuteChanged(); } }
    }
}
