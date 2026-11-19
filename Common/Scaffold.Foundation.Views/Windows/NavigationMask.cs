using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Scaffold.Mvvm.Region;
using Scaffold.Mvvm.Region.Services;

namespace Scaffold.Foundation.Views.Windows;

public sealed class NavigationMask : Border, IRegionAnimation {
    private int _generation;

    public async Task PlayOnceAsync(Control host, CancellationToken cancellationToken) {
        cancellationToken.ThrowIfCancellationRequested();
        if (AdornerLayer.GetAdornerLayer(host) is not { } layer) return;
        AdornerLayer.SetAdornedElement(this, host);
        if (!layer.Children.Contains(this)) layer.Children.Add(this);
        var generation = ++_generation;
        try {
            do {
                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
            } while (RegionManager.IsNavigating(host));

        } finally {
            if (_generation == generation) {
                layer.Children.Remove(this);
                AdornerLayer.SetAdornedElement(this, null);
            }
        }
    }

}
