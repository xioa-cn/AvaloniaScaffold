using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Ursa.Controls;

namespace Scaffold.Authorization.AutoGen;

public static class ButtonPermissionCatalog {
    private static readonly SortedDictionary<string, string[]> Pages = new(StringComparer.Ordinal);

    public static IReadOnlyDictionary<string, string[]> Snapshot() {
        lock (Pages) return Pages.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray());
    }

    public static void Register(string route, params string?[] names) {
        lock (Pages) Pages.Add(route, names.OfType<string>().Order(StringComparer.Ordinal).ToArray());
    }

    public static string? Name<TPage,TControl>(string name, Func<TPage,TControl> member) =>
        member is Func<TPage, Button> or Func<TPage, SplitButton> or Func<TPage, MenuItem> or Func<TPage, NavMenuItem>
            or Func<TPage, ToggleSwitch> or Func<TPage, ListBoxItem> or Func<TPage, ComboBoxItem> or Func<TPage, TabItem>
            or Func<TPage, Expander> ? name : null;
}
