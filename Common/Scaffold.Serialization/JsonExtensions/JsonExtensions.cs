using System;
using System.Text.Json;
using Scaffold.Common.Package.RustSharp;

namespace Scaffold.Serialization.JsonExtensions;

public static class JsonExtensions {
    public static Result<string, Exception> ToJsonString<T>(this T obj, JsonSerializerOptions? jsonSerializerOptions = null)
        where T : class {
        try {
            var json = JsonSerializer.Serialize(obj, jsonSerializerOptions ?? GlobalJsonOptions.JsonSerializerOptions);
            return Result<string, Exception>.Ok(json);
        } catch (Exception exception) {
            return Result<string, Exception>.Err(exception);
        }
    }

    public static Result<T, Exception> JsonToModel<T>(this string jsonStr, JsonSerializerOptions? jsonSerializerOptions = null)
        where T : class {
        try {
            ArgumentNullException.ThrowIfNull(jsonStr);
            var model = JsonSerializer.Deserialize<T>(jsonStr, jsonSerializerOptions ?? GlobalJsonOptions.JsonSerializerOptions);
            return model is null
                ? Result<T, Exception>.Err(new JsonException($"JSON 反序列化结果为 null，无法转换为非空类型 '{typeof(T)}'。"))
                : Result<T, Exception>.Ok(model);
        } catch (Exception exception) {
            return Result<T, Exception>.Err(exception);
        }
    }
}
