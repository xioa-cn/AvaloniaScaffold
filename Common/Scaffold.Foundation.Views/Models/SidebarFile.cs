using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Encodings.Web;

namespace Scaffold.Foundation.Views.Models;

internal static class SidebarFile {
    internal static string PathName => Path.Combine(AppContext.BaseDirectory, "router.json");
    internal static event Action? Saved;
    internal static JsonObject Read() => JsonNode.Parse(File.ReadAllText(PathName))?.AsObject()
        ?? throw new InvalidDataException(LangSource.Instance.RouteEditor_InvalidFile);

    internal static HashSet<string> SettingsTargets() => SettingPage.All.Select(page => page.Target).ToHashSet(StringComparer.Ordinal);

    internal static bool ExcludeSettings(JsonArray items, HashSet<string> targets) {
        var changed = false;
        for (var index = items.Count - 1; index >= 0; index--) {
            var item = items[index];
            if (item?["target"] is JsonValue target && targets.Contains(target.GetValue<string>())) {
                items.RemoveAt(index);
                changed = true;
            } else if (item?["items"] is JsonArray children && ExcludeSettings(children, targets)) {
                if (children.Count == 0) items.RemoveAt(index);
                changed = true;
            }
        }
        return changed;
    }

    internal static void Save(JsonArray groups, JsonArray original) {
        var document = Read();
        if (!JsonNode.DeepEquals(document["groups"], original)) throw new IOException(LangSource.Instance.RouteEditor_Conflict);
        if (ExcludeSettings((JsonArray)groups.DeepClone(), SettingsTargets())) throw new IOException(LangSource.Instance.RouteEditor_Conflict);
        document["groups"] = groups;
        Write(document);
    }

    internal static bool CanNavigate(string target) {
        if (!Route.IsAllowed(target, null)) return false;
        if (Scaffold.Authorization.Utils.Online.Shared.IsSuperuser) return true;
        var page = SettingPage.All.FirstOrDefault(page => page.Target == target);
        return page == null || page.ToRoute(Read()["settings"]?.AsArray()).Allowed;
    }

    internal static void SaveSettings(JsonArray original, JsonArray settings) {
        if (!Scaffold.Authorization.Utils.Online.Shared.IsSuperuser) throw new UnauthorizedAccessException();
        var document = Read();
        if (!JsonNode.DeepEquals(document["settings"] ?? new JsonArray(), original)) throw new IOException(LangSource.Instance.RouteEditor_Conflict);
        document["settings"] = settings.DeepClone();
        Write(document);
    }

    private static void Write(JsonObject document) {
        var temp = PathName + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            using (var stream = File.Create(temp))
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
                document.WriteTo(writer);
            File.Move(temp, PathName, true);
        } finally { File.Delete(temp); }
        Saved?.Invoke();
    }
}
