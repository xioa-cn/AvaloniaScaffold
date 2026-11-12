namespace Scaffold.Mvvm.Region;

public interface IRegionBehaviorCollection : IEnumerable<IRegionBehavior>
{
    IRegionBehavior this[string key] { get; }
    /// <summary>检查指定键是否存在。</summary>
    bool ContainsKey(string key);
    /// <summary>添加并附加行为，拒绝重复键和跨区域共享行为。</summary>
    void Add(string key, IRegionBehavior behavior);
    /// <summary>移除行为；实现 IDisposable 的行为会被释放。</summary>
    void Remove(string key);
}