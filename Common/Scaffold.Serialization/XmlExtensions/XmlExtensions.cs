using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using Scaffold.Common.Package.RustSharp;

namespace Scaffold.Serialization.XmlExtensions;

public static class XmlExtensions {
    public static Result<string, Exception> ToXmlString<T>(this T obj, XmlWriterSettings? xmlWriterSettings = null)
        where T : class {
        try {
            var settings = xmlWriterSettings?.Clone() ?? GlobalXmlOptions.XmlWriterSettings;
            using var textWriter = new EncodedStringWriter(settings.Encoding);
            using (var writer = XmlWriter.Create(textWriter, settings)) {
                new XmlSerializer(typeof(T)).Serialize(writer, obj);
            }
            return Result<string, Exception>.Ok(textWriter.ToString());
        } catch (Exception exception) {
            return Result<string, Exception>.Err(exception);
        }
    }

    public static Result<T, Exception> XmlToModel<T>(this string xmlStr, XmlReaderSettings? xmlReaderSettings = null)
        where T : class {
        try {
            ArgumentNullException.ThrowIfNull(xmlStr);
            using var textReader = new StringReader(xmlStr);
            using var reader = XmlReader.Create(textReader, GlobalXmlOptions.GetReaderSettings(xmlReaderSettings));
            return Result<T, Exception>.Ok(XmlSerialization.Deserialize<T>(reader));
        } catch (Exception exception) {
            return Result<T, Exception>.Err(exception);
        }
    }

    private sealed class EncodedStringWriter : StringWriter {
        public EncodedStringWriter(Encoding encoding) : base(CultureInfo.InvariantCulture) {
            Encoding = encoding;
        }

        public override Encoding Encoding { get; }
    }
}
