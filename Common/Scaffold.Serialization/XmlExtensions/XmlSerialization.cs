using System.Xml;
using System.Xml.Serialization;
using Scaffold.Common.Package.RustSharp;

namespace Scaffold.Serialization.XmlExtensions;

public static class XmlSerialization {
    public static Result<T, Exception> ReadXml<T>(string filePath, XmlReaderSettings? xmlReaderSettings = null)
        where T : notnull {
        try {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            using var stream = File.OpenRead(filePath);
            using var reader = XmlReader.Create(stream, GlobalXmlOptions.GetReaderSettings(xmlReaderSettings));
            return Result<T, Exception>.Ok(Deserialize<T>(reader));
        } catch (Exception exception) {
            return Result<T, Exception>.Err(exception);
        }
    }

    public static Result<Unit, Exception> WriteXml<T>(this T obj, string filePath,
        XmlWriterSettings? xmlWriterSettings = null) {
        try {
            ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
            var fullPath = Path.GetFullPath(filePath);
            var settings = xmlWriterSettings?.Clone() ?? GlobalXmlOptions.XmlWriterSettings;
            using var stream = new MemoryStream();
            using (var writer = XmlWriter.Create(stream, settings)) {
                new XmlSerializer(typeof(T)).Serialize(writer, obj);
            }
            var xml = stream.ToArray();
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory)) {
                Directory.CreateDirectory(directory);
            }
            File.WriteAllBytes(fullPath, xml);
            return Result<Unit, Exception>.Ok(Unit.Value);
        } catch (Exception exception) {
            return Result<Unit, Exception>.Err(exception);
        }
    }

    internal static T Deserialize<T>(XmlReader reader) where T : notnull {
        var model = new XmlSerializer(typeof(T)).Deserialize(reader);
        if (model is null) {
            throw new XmlException($"XML 反序列化结果为 null，无法转换为非空类型 '{typeof(T)}'。");
        }
        while (reader.Read()) {
        }
        return (T)model;
    }
}
