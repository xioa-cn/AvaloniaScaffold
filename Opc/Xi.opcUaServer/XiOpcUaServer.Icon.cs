using Avalonia.Media;
using Scaffold.Mvvm.Desktops;

namespace Scaffold.Modules.XiOpcUaServer;

public partial class XiOpcUaServer : INavIcon {
    public Geometry? Icon(string navKeyed) => navKeyed == XiOpcUaServerCfg.Module
        ? Geometry.Parse("M3,5 H9 L11,7 H21 V19 H3 Z")
        : null;
}
