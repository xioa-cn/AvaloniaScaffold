using Avalonia.Media;
using Scaffold.Mvvm.Desktops;

namespace Scaffold.Modules.Scaffold.Docs;

public partial class DocsModule : INavIcon {
    public Geometry? Icon(string navKeyed) => navKeyed == DocsModuleCfg.Module
        ? Geometry.Parse("M3,5 H9 L11,7 H21 V19 H3 Z")
        : null;
}
