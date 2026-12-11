using System.Text;
using Scaffold.Common.Package.RustSharp;
using YamlDotNet.Serialization;

namespace Scaffold.Serialization.YAMLExtensions;

public static class YamlSerialization {
    public static Result<T, Exception> ReadYaml<T>(string filePath, IDeserializer? deserializer = null) where T : notnull {
        try {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            return File.ReadAllText(filePath).YamlToModel<T>(deserializer);
        } catch (Exception exception) {
            return Result<T, Exception>.Err(exception);
        }
    }

    public static Result<Unit, Exception> WriteYaml<T>(this T obj, string filePath, ISerializer? serializer = null) {
        try {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            var yaml = YamlExtensions.Serialize(obj, serializer);
            AtomicFile.Write(Path.GetFullPath(filePath), Encoding.UTF8.GetBytes(yaml));
            return Result<Unit, Exception>.Ok(Unit.Value);
        } catch (Exception exception) {
            return Result<Unit, Exception>.Err(exception);
        }
    }
}
