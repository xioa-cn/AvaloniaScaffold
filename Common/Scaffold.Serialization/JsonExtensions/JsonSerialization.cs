using System.Text.Json;
using Scaffold.Common.Package.RustSharp;

namespace Scaffold.Serialization.JsonExtensions;

public static class JsonSerialization {
    public static Result<T, Exception> ReadJson<T>(string filePath, JsonSerializerOptions? jsonSerializerOptions = null)
        where T : notnull {
        try {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            using var stream = File.OpenRead(filePath);
            var model = JsonSerializer.Deserialize<T>(stream, jsonSerializerOptions ?? GlobalJsonOptions.JsonSerializerOptions);
            return model is null
                ? Result<T, Exception>.Err(new JsonException($"文件 '{filePath}' 的 JSON 反序列化结果为 null，无法转换为非空类型 '{typeof(T)}'。"))
                : Result<T, Exception>.Ok(model);
        } catch (Exception exception) {
            return Result<T, Exception>.Err(exception);
        }
    }

    public static Result<Unit, Exception> WriteJson<T>(this T obj, string filePath,
        JsonSerializerOptions? jsonSerializerOptions = null) {
        try {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            var fullPath = Path.GetFullPath(filePath);
            var json = JsonSerializer.SerializeToUtf8Bytes(obj, jsonSerializerOptions ?? GlobalJsonOptions.JsonSerializerOptions);
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory)) {
                Directory.CreateDirectory(directory);
            }
            File.WriteAllBytes(fullPath, json);
            return Result<Unit, Exception>.Ok(Unit.Value);
        } catch (Exception exception) {
            return Result<Unit, Exception>.Err(exception);
        }
    }
}
