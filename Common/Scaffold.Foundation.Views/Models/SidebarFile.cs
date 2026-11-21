using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Encodings.Web;

namespace Scaffold.Foundation.Views.Models;

internal static class SidebarFile {
    internal static string PathName => Path.Combine(AppContext.BaseDirectory, "router.json");
    internal static event Action? Saved;
    internal static JsonObject Read() => JsonNode.Parse(File.ReadAllText(PathName))?.AsObject()
        ?? throw new InvalidDataException(LangSource.Instance.RouteEditor_InvalidFile);

    internal static void Save(JsonArray groups, JsonArray original) {
        var document = Read();
        if (!JsonNode.DeepEquals(document["groups"], original)) throw new IOException(LangSource.Instance.RouteEditor_Conflict);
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
