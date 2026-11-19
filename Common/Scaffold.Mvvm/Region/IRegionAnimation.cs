using Avalonia.Controls;

namespace Scaffold.Mvvm.Region;

public interface IRegionAnimation {
    /// <summary>在 UI 线程播放一个有限时长的周期；卸载时响应取消，并恢复宿主原有的视觉状态。</summary>
    Task PlayOnceAsync(Control host, CancellationToken cancellationToken);
}