namespace Scaffold.Mvvm.Region;

public interface IRegionCollection : IEnumerable<IRegion>
{
    IRegion this[string regionName] { get; }
    /// <summary>检查区域是否已注册。</summary>
    bool ContainsRegionWithName(string regionName);
    /// <summary>按名称注册区域，拒绝重复名称和重复实例。</summary>
    void Add(string regionName, IRegion region);
    /// <summary>移除区域注册，不释放区域视图。</summary>
    void Remove(string regionName);
}