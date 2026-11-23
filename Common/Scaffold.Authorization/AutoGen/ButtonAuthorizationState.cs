using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Scaffold.Authorization.AuthorizationMapper.Repositories;
using Scaffold.Authorization.Utils;
using Ursa.Controls;

namespace Scaffold.Authorization.AutoGen;

public sealed class ButtonAuthorizationState {
    private readonly Dictionary<string, IDisposable> _disabled = new(StringComparer.Ordinal);
    private Action? _refreshIfAttached;

    public static void Collect(Dictionary<string, InputElement> controls, string name, object? candidate) {
        if (candidate is Button or SplitButton or MenuItem or NavMenuItem or ToggleSwitch or ListBoxItem or ComboBoxItem or TabItem or Expander)
            controls.Add(name, (InputElement)candidate);
    }

    public void Apply(IReadOnlyDictionary<string, InputElement> controls, IReadOnlyList<string> allowed) {
        var grants = allowed.ToHashSet(StringComparer.Ordinal);
        foreach (var (name, control) in controls) {
            if (grants.Contains(name)) {
                if (_disabled.Remove(name, out var restriction)) restriction.Dispose();
            } else if (!_disabled.ContainsKey(name)) {
                _disabled.Add(name, control.SetValue(InputElement.IsEnabledProperty, false, BindingPriority.Animation)!);
            }
        }
    }

    public void Prepare<T>(T page, IButtonPermissionRepository permissions) where T : Control, IAuthorizationScaffoldPage {
        page.LoadAuthorization([]);
        if (_refreshIfAttached != null) { _refreshIfAttached(); return; }
        var generation = 0;
        bool attached = false;
        _refreshIfAttached = Refresh;
        page.AttachedToVisualTree += (_, _) => Start();
        void Start() {
            if (attached) return;
            attached = true;
            Online.Shared.UserChanged += Refresh;
            ButtonPermissionRepository.Changed += PolicyChanged;
            Refresh();
        }
        page.DetachedFromVisualTree += (_, _) => {
            attached = false;
            generation++;
            Online.Shared.UserChanged -= Refresh;
            ButtonPermissionRepository.Changed -= PolicyChanged;
        };
        if (page.IsAttachedToVisualTree()) Start();

        void PolicyChanged(string route) { if (route == page.AuthorizationRoute) Refresh(); }
        async void Refresh() {
            if (!Dispatcher.UIThread.CheckAccess()) { Dispatcher.UIThread.Post(Refresh); return; }
            if (!attached) return;
            var request = ++generation;
            var user = Online.Shared.User;
            if (Online.Shared.IsSuperuser) {
                page.LoadAuthorization(page.InputElements.Keys.ToArray());
                return;
            }
            page.LoadAuthorization([]);
            try {
                var denied = await permissions.GetDeniedAsync(page.AuthorizationRoute, user?.Level);
                if (attached && request == generation && user == Online.Shared.User)
                    page.LoadAuthorization(page.InputElements.Keys.Where(name => !denied.Contains(name)).ToArray());
            } catch (Exception error) {
                System.Diagnostics.Trace.TraceError("Button permissions for {0}: {1}", page.AuthorizationRoute, error);
            }
        }
    }
}
