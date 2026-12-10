namespace Xi.Opc.Plugins.Base;

public interface IDeviceDriver {
    string Id { get; }
    IDeviceConnection Connect(IReadOnlyDictionary<string, string> settings);
}

public interface IDeviceConnection : IDisposable {
    object Read(DevicePoint point);
    IReadOnlyList<object> ReadBatch(IReadOnlyList<DevicePoint> points);
    void Write(DevicePoint point, object value);
}

public enum PointType { Boolean, Int16, Int32, Float }
public sealed record DevicePoint(string Name, string Address, PointType Type);
