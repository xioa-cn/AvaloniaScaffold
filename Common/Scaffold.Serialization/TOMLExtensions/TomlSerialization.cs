using System;
using System.IO;
using Tomlyn;
using Scaffold.Common.Package.RustSharp;

namespace Scaffold.Serialization.TOMLExtensions;

public static class TomlSerialization {
    public static Result<T, Exception> ReadToml<T>(string filePath, TomlSerializerOptions? options = null) where T : notnull {
        try {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            var toml = File.ReadAllText(filePath);
            return toml.TomlToModel<T>(options);
        } catch (Exception exception) {
            return Result<T, Exception>.Err(exception);
        }
    }

    public static Result<Unit, Exception> WriteToml<T>(this T obj, string filePath, TomlSerializerOptions? options = null) {
        try {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            var fullPath = Path.GetFullPath(filePath);
            var toml = TomlSerializer.Serialize(obj, options);
            AtomicFile.Write(fullPath, System.Text.Encoding.UTF8.GetBytes(toml));
            return Result<Unit, Exception>.Ok(Unit.Value);
        } catch (Exception exception) {
            return Result<Unit, Exception>.Err(exception);
        }
    }
}
