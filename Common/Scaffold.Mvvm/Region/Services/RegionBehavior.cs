namespace Scaffold.Mvvm.Region.Services;

/// <summary>区域行为基类，同一行为实例仅能附加一次。</summary>
public abstract class RegionBehavior : IRegionBehavior {
    private bool _attached;
    public string Key { get; set; } = "";
    public IRegion Region { get; set; } = null!;

    /// <summary>验证区域和键后附加行为，重复调用不重复订阅事件。</summary>
    public void Attach() {
        if (_attached) { return; }
        ArgumentNullException.ThrowIfNull(Region);
        ArgumentException.ThrowIfNullOrWhiteSpace(Key);
        OnAttach();
        _attached = true;
    }

    /// <summary>由派生行为实现事件订阅或区域初始化。</summary>
    protected abstract void OnAttach();
}
