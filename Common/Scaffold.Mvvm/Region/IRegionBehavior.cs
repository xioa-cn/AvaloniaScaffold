namespace Scaffold.Mvvm.Region;

public interface IRegionBehavior
{
    string Key { get; set; }
    IRegion Region { get; set; }
    /// <summary>将行为附加到 Region，使用 Key 标识行为。</summary>
    void Attach();
}