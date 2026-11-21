using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Encodings.Web;

namespace Scaffold.Foundation.Views.Models;

internal static class SidebarFile {
    internal static string PathName => Path.Combine(AppContext.BaseDirectory, "router.json");
    internal static event Action? Saved;
    internal static JsonObject Read() => JsonNode.Parse(File.ReadAllText(PathName))?.AsObject()
        ?? throw new InvalidDataException(LangSource.Instance.RouteEditor_InvalidFile);

    internal static HashSet<string> SettingsTargets(JsonObject document) =>
        (document["settings"]?.AsArray() ?? []).Select(item => (string?)item?["target"]).OfType<string>().ToHashSet(StringComparer.Ordinal);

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
        if (ExcludeSettings((JsonArray)groups.DeepClone(), SettingsTargets(document))) throw new IOException(LangSource.Instance.RouteEditor_Conflict);
        document["groups"] = groups;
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
