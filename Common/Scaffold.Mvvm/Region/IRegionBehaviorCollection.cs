namespace Scaffold.Mvvm.Region;

public interface IRegionBehaviorCollection : IEnumerable<IRegionBehavior>
{
    IRegionBehavior this[string key] { get; }
    bool ContainsKey(string key);
    void Add(string key, IRegionBehavior behavior);
    void Remove(string key);
}