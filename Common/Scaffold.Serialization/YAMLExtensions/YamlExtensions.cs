using Scaffold.Common.Package.RustSharp;
using YamlDotNet.Serialization;

namespace Scaffold.Serialization.YAMLExtensions;

public static class YamlExtensions {
    internal static string Serialize<T>(T obj, ISerializer? serializer) =>
        (serializer ?? new SerializerBuilder().Build()).Serialize(obj);

    public static Result<string, Exception> ToYamlString<T>(this T obj, ISerializer? serializer = null) {
        try {
            return Result<string, Exception>.Ok(Serialize(obj, serializer));
        } catch (Exception exception) {
            return Result<string, Exception>.Err(exception);
        }
    }

    public static Result<T, Exception> YamlToModel<T>(this string yaml, IDeserializer? deserializer = null) where T : notnull {
        try {
            ArgumentNullException.ThrowIfNull(yaml);
            var model = (deserializer ?? new DeserializerBuilder().Build()).Deserialize<T>(yaml)
                        ?? throw new InvalidDataException($"YAML 反序列化结果为 null，无法转换为非空类型 '{typeof(T)}'。");
            return Result<T, Exception>.Ok(model);
        } catch (Exception exception) {
            return Result<T, Exception>.Err(exception);
        }
    }
}
