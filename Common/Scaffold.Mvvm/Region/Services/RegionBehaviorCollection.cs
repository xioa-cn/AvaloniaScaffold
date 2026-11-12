using System.Collections;
using Avalonia.Threading;

namespace Scaffold.Mvvm.Region.Services;

/// <summary>管理区域行为；实现 IDisposable 的行为在移除时解除订阅。</summary>
public sealed class RegionBehaviorCollection : IRegionBehaviorCollection {
    private readonly IRegion _region;
    private readonly Dictionary<string, IRegionBehavior> _behaviors = new(StringComparer.Ordinal);
    public IRegionBehavior this[string key] => _behaviors[key];

    /// <summary>创建属于指定区域的行为集合。</summary>
    public RegionBehaviorCollection(IRegion region) => _region = region ?? throw new ArgumentNullException(nameof(region));

    /// <summary>检查行为键。</summary>
    public bool ContainsKey(string key) => _behaviors.ContainsKey(key);

    /// <summary>设置行为的区域与键后附加，附加失败时撤销注册。</summary>
    public void Add(string key, IRegionBehavior behavior) {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(behavior);
        if (_behaviors.ContainsKey(key) || _behaviors.Values.Any(item => ReferenceEquals(item, behavior)) ||
            (behavior.Region is not null && !ReferenceEquals(behavior.Region, _region))) {
            throw new InvalidOperationException($"行为 '{key}' 已附加或属于其他区域。");
        }
        behavior.Key = key;
        behavior.Region = _region;
        _behaviors.Add(key, behavior);
        try { behavior.Attach(); } catch {
            _behaviors.Remove(key);
            if (behavior is IDisposable disposable) { disposable.Dispose(); }
            throw;
        }
    }

    /// <summary>移除行为并释放其订阅；非 IDisposable 行为应避免持有长期订阅。</summary>
    public void Remove(string key) {
        Dispatcher.UIThread.VerifyAccess();
        if (_behaviors.Remove(key, out var behavior) && behavior is IDisposable disposable) { disposable.Dispose(); }
    }

    /// <summary>枚举所有行为。</summary>
    public IEnumerator<IRegionBehavior> GetEnumerator() => _behaviors.Values.GetEnumerator();

    /// <summary>提供非泛型枚举。</summary>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
