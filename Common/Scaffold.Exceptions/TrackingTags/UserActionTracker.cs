using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging;

namespace Scaffold.Exceptions.TrackingTags;

internal sealed class UserActionTracker : IDisposable {
    private readonly ILogger _logger;
    private readonly List<IDisposable> _subscriptions = [];
    private readonly Dictionary<int, Gesture> _pressed = [];
    private WeakReference<Control>? _editing;
    private WeakReference<Control>? _wheelTarget;
    private long _lastWheel;
    private bool _disposed;

    private sealed record Gesture(Control Target, string Window, string Page, string Id, string? Caption, string? Before);

    internal UserActionTracker(ILogger logger) {
        _logger = logger;
        Observe(InputElement.PointerPressedEvent, (_, args) => {
            if (Capture(args.Source) is { } gesture) _pressed[args.Pointer.Id] = gesture;
        });
        Observe(InputElement.PointerReleasedEvent, (_, args) => {
            if (_pressed.Remove(args.Pointer.Id, out var gesture) || (gesture = Capture(args.Source)) != null)
                Finish(gesture, $"Pointer.{args.InitialPressMouseButton}");
        });
        Observe(InputElement.KeyDownEvent, (_, args) => {
            if (args.Key is Key.Enter or Key.Space or Key.Escape or Key.Tab or Key.Up or Key.Down or Key.Left
                or Key.Right or Key.Home or Key.End or Key.PageUp or Key.PageDown) {
                if (Capture(args.Source) is { } gesture && !(gesture.Target is TextBox && args.Key == Key.Space))
                    Finish(gesture, $"Keyboard.{args.Key}");
            }
        });
        Observe(InputElement.TextInputEvent, (_, args) => {
            if (FindControl(args.Source) is not { } target ||
                (_editing?.TryGetTarget(out var previous) == true && previous == target)) return;
            _editing = new(target);
            if (Capture(target) is { } gesture) Finish(gesture, "Text.Edit");
        });
        Observe(InputElement.LostFocusEvent, (_, _) => _editing = null, RoutingStrategies.Bubble);
        Observe(InputElement.PointerWheelChangedEvent, (_, args) => {
            var now = Environment.TickCount64;
            var target = FindControl(args.Source);
            if (target == null) return;
            var repeat = _wheelTarget?.TryGetTarget(out var previous) == true && previous == target &&
                         now - _lastWheel < 400;
            _lastWheel = now;
            if (repeat) return;
            _wheelTarget = new(target);
            if (Capture(target) is { } gesture) Finish(gesture, "Wheel");
        });
        TrackingTagsExtensions.ExplicitAction += OnExplicitAction;
    }

    private void Observe<T>(RoutedEvent<T> routedEvent, Action<TopLevel, T> callback,
        RoutingStrategies route = RoutingStrategies.Tunnel) where T : RoutedEventArgs =>
        _subscriptions.Add(routedEvent.AddClassHandler<TopLevel>(callback, route, handledEventsToo: true));

    private void OnExplicitAction(string source, string id, string? caption) =>
        Write("Invoke", source, "-", source, id, Caption(caption), null, null);

    private static Control? FindControl(object? source) {
        Control? fallback = null;
        for (var visual = source as Visual; visual != null; visual = visual.GetVisualParent()) {
            if (visual is not Control control) continue;
            if (TrackingTag.GetId(control) != null) return control;
            if (control.TemplatedParent is Control owner &&
                control.Name?.StartsWith("PART_", StringComparison.Ordinal) == true)
                control = owner;
            fallback ??= control;
            if (control.Focusable ||
                control is Button or MenuItem or TextBox or RangeBase or Expander or SelectingItemsControl)
                return control;
        }

        return fallback;
    }

    private static Gesture? Capture(object? source) {
        if (FindControl(source) is not { } control) return null;
        if (control is ComboBoxItem item && item.FindLogicalAncestorOfType<ComboBox>() is { } combo) control = combo;
        var window = TopLevel.GetTopLevel(control);
        var page = control.FindAncestorOfType<UserControl>()?.GetType().Name ?? "-";
        var id = TrackingTag.GetId(control) ?? control.Name;
        if (string.IsNullOrEmpty(id)) {
            var parts = new Stack<string>();
            for (Visual? node = control; node != null && node != window; node = node.GetVisualParent()) {
                if (node is Control { Name.Length: > 0 } named) {
                    parts.Push(named.Name!);
                    break;
                }

                var parent = node.GetVisualParent();
                parts.Push(
                    $"{node.GetType().Name}[{parent?.GetVisualChildren().TakeWhile(child => child != node).Count() ?? 0}]");
            }

            id = string.Join('/', parts);
        }

        var caption = control switch {
            Button button => Caption(button.Content),
            MenuItem menu => Caption(menu.Header),
            _ => null
        };
        return new(control, window?.GetType().Name ?? "-", page, id, caption, State(control));
    }

    private static string? Caption(object? content) {
        var text = content switch {
            Control { IsVisible: false } => null,
            string value => value,
            TextBlock label => label.Text,
            Panel panel => string.Join(" ", panel.Children.Select(child => Caption(child)).Where(value => value != null)),
            Border border => Caption(border.Child),
            _ => null
        };
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();
        return string.Concat(text.Take(160).Select(character => char.IsControl(character) ? ' ' : character));
    }

    private static string? State(Control target) => target switch {
        ToggleButton button => button.IsChecked?.ToString() ?? "Mixed",
        SelectingItemsControl selection => selection.SelectedIndex.ToString(CultureInfo.InvariantCulture),
        ListBoxItem item => item.IsSelected.ToString(),
        TreeViewItem item => item.IsSelected.ToString(),
        Expander expander => expander.IsExpanded.ToString(),
        RangeBase range => range.Value.ToString(CultureInfo.InvariantCulture),
        NumericUpDown numeric => numeric.Value?.ToString(CultureInfo.InvariantCulture),
        _ => null
    };

    private void Finish(Gesture gesture, string action) {
        Dispatcher.UIThread.Post(() => {
            if (!_disposed)
                Write(action, gesture.Window, gesture.Page, gesture.Target.GetType().Name, gesture.Id, gesture.Caption, gesture.Before,
                    State(gesture.Target));
        }, DispatcherPriority.Input);
    }

    private void Write(string action, string window, string page, string control, string id, string? caption, string? before,
        string? after) {
        if (caption != null) {
            _logger.LogInformation("{Action} | {Window}/{Page} | {ControlType} {ControlId} | Content={ControlContent} | {Before} -> {After}",
                action, window, page, control, id, caption, before, after);
        } else {
            _logger.LogInformation("{Action} | {Window}/{Page} | {ControlType} {ControlId} | {Before} -> {After}",
                action, window, page, control, id, before, after);
        }
    }

    public void Dispose() {
        _disposed = true;
        foreach (var subscription in _subscriptions) subscription.Dispose();
        TrackingTagsExtensions.ExplicitAction -= OnExplicitAction;
        _pressed.Clear();
    }
}