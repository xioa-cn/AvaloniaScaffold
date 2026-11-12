namespace Scaffold.Mvvm.Region;

public interface IRegionCollection : IEnumerable<IRegion>
{
    IRegion this[string regionName] { get; }
    bool ContainsRegionWithName(string regionName);
    void Add(string regionName, IRegion region);
    void Remove(string regionName);
}