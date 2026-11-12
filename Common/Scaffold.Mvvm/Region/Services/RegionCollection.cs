using System.Collections;
using Avalonia.Threading;

namespace Scaffold.Mvvm.Region.Services;

/// <summary>区域名称区分大小写；集合变更必须发生在 UI 线程。</summary>
public sealed class RegionCollection : IRegionCollection {
    private readonly Dictionary<string, IRegion> _regions = new(StringComparer.Ordinal);
    private readonly Action<IRegion>? _onAdded;
    public IRegion this[string regionName] => _regions[regionName];

    /// <summary>创建区域集合，可在区域加入时执行延迟视图注册。</summary>
    public RegionCollection(Action<IRegion>? onAdded = null) => _onAdded = onAdded;

    /// <summary>检查区域名称是否已注册。</summary>
    public bool ContainsRegionWithName(string regionName) => _regions.ContainsKey(regionName);

    /// <summary>添加区域并执行添加通知；通知失败时撤销集合注册。</summary>
    public void Add(string regionName, IRegion region) {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentException.ThrowIfNullOrWhiteSpace(regionName);
        ArgumentNullException.ThrowIfNull(region);
        if (_regions.ContainsKey(regionName) || _regions.Values.Any(item => ReferenceEquals(item, region))) {
            throw new InvalidOperationException($"区域 '{regionName}' 或该区域实例已注册。");
        }
        var previousName = region.Name;
        region.Name = regionName;
        _regions.Add(regionName, region);
        try { _onAdded?.Invoke(region); } catch {
            _regions.Remove(regionName);
            region.Name = previousName;
            throw;
        }
    }

    /// <summary>移除区域注册，不释放由容器拥有的视图和服务。</summary>
    public void Remove(string regionName) {
        Dispatcher.UIThread.VerifyAccess();
        _regions.Remove(regionName);
    }

    /// <summary>枚举所有已注册区域。</summary>
    public IEnumerator<IRegion> GetEnumerator() => _regions.Values.GetEnumerator();

    /// <summary>提供非泛型枚举。</summary>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
