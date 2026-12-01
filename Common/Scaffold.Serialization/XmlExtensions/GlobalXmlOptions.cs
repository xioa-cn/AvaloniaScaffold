using System;
using System.Text;
using System.Threading;
using System.Xml;

namespace Scaffold.Serialization.XmlExtensions;

public static class GlobalXmlOptions {
    private static XmlWriterSettings _writerSettings = new() {
        Encoding = new UTF8Encoding(false)
    };

    private static XmlReaderSettings _readerSettings = new() {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        ConformanceLevel = ConformanceLevel.Document
    };

    public static XmlWriterSettings XmlWriterSettings => Volatile.Read(ref _writerSettings).Clone();

    public static XmlReaderSettings XmlReaderSettings => Volatile.Read(ref _readerSettings).Clone();

    public static void SetGlobalXmlWriterSettings(XmlWriterSettings settings) {
        ArgumentNullException.ThrowIfNull(settings);
        Volatile.Write(ref _writerSettings, settings.Clone());
    }

    public static void SetGlobalXmlReaderSettings(XmlReaderSettings settings) {
        ArgumentNullException.ThrowIfNull(settings);
        Volatile.Write(ref _readerSettings, GetReaderSettings(settings));
    }

    internal static XmlReaderSettings GetReaderSettings(XmlReaderSettings? settings) {
        var snapshot = settings?.Clone() ?? XmlReaderSettings;
        snapshot.DtdProcessing = DtdProcessing.Prohibit;
        snapshot.XmlResolver = null;
        snapshot.ConformanceLevel = ConformanceLevel.Document;
        return snapshot;
    }
}
