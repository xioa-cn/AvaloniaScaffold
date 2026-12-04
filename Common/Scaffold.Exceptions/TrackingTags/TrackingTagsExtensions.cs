using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.Logging;

namespace Scaffold.Exceptions.TrackingTags;

public static class TrackingTagsExtensions {
    public const string LoggerCategory = "Scaffold.UserActions";

    public static AppBuilder UseUserActionTracking(this AppBuilder builder, ILoggerFactory factory) =>
        builder.AfterSetup(setup => {
            var app = setup.Instance!;
            if (app.ApplicationLifetime is not IControlledApplicationLifetime lifetime) return;
            var subscription = app.TrackUserActions(factory);
            void OnExit(object? sender, ControlledApplicationLifetimeExitEventArgs args) {
                lifetime.Exit -= OnExit;
                subscription.Dispose();
            }
            lifetime.Exit += OnExit;
        });

    public static IDisposable TrackUserActions(this Application application, ILoggerFactory factory) {
        ArgumentNullException.ThrowIfNull(application);
        application.Dispatcher.VerifyAccess();
        return new UserActionTracker(factory.CreateLogger(LoggerCategory));
    }

    internal static event Action<string, string, string?>? ExplicitAction;
    public static void RecordUserAction(string source, string actionId, string? caption = null) =>
        ExplicitAction?.Invoke(source, actionId, caption);
}

public sealed class TrackingTag : AvaloniaObject {
    public static readonly AttachedProperty<string?> IdProperty =
        AvaloniaProperty.RegisterAttached<TrackingTag, Control, string?>("Id");
    public static string? GetId(Control control) => control.GetValue(IdProperty);
    public static void SetId(Control control, string? value) => control.SetValue(IdProperty, value);
}