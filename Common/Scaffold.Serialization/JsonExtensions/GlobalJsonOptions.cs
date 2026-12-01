using System;
using System.Text.Json;
using System.Threading;

namespace Scaffold.Serialization.JsonExtensions;

public static class GlobalJsonOptions {
    private static JsonSerializerOptions _options = System.Text.Json.JsonSerializerOptions.Default;

    public static JsonSerializerOptions JsonSerializerOptions => Volatile.Read(ref _options);

    public static void SetGlobalJsonSerializerOptions(JsonSerializerOptions options) {
        ArgumentNullException.ThrowIfNull(options);
        var snapshot = new JsonSerializerOptions(options);
        snapshot.MakeReadOnly(populateMissingResolver: true);
        Volatile.Write(ref _options, snapshot);
    }
}
