using Xi.Opc.Plugins.Base;

namespace Xi.Opc.Plugins.Inovance;

public sealed class Inovance : IDeviceDriver {
    public string Id => "Inovance";

    public IDeviceConnection Connect(IReadOnlyDictionary<string, string> settings) => ModbusTcpConnection.Connect(settings);
}
