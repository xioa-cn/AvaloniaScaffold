namespace Scaffold.Mvvm.Region;

public interface IRegionBehavior
{
    string Key { get; set; }
    IRegion Region { get; set; }
    void Attach();
}