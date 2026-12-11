using System;
using Tomlyn;
using Scaffold.Common.Package.RustSharp;

namespace Scaffold.Serialization.TOMLExtensions;

public static class TomlExtensions {
    public static Result<string, Exception> ToTomlString<T>(this T obj, TomlSerializerOptions? options = null) {
        try {
            var toml = TomlSerializer.Serialize(obj, options);
            return Result<string, Exception>.Ok(toml);
        } catch (Exception exception) {
            return Result<string, Exception>.Err(exception);
        }
    }

    public static Result<T, Exception> TomlToModel<T>(this string toml, TomlSerializerOptions? options = null) where T : notnull {
        try {
            ArgumentNullException.ThrowIfNull(toml);
            var model = TomlSerializer.Deserialize<T>(toml, options)
                        ?? throw new InvalidDataException($"TOML 反序列化结果为 null，无法转换为非空类型 '{typeof(T)}'。");
            return Result<T, Exception>.Ok(model);
        } catch (Exception exception) {
            return Result<T, Exception>.Err(exception);
        }
    }
}
