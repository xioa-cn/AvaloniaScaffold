using Avalonia.Media;

namespace Scaffold.Mvvm.Desktops;

public interface INavIcon {
    Geometry? Icon(string navKeyed);
}