using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Styling;

namespace Scaffold.Mvvm.Region.Services;

public sealed class RegionFadeAnimation : IRegionAnimation {
    public Task PlayOnceAsync(Control host, CancellationToken cancellationToken) {
        var opacity = host.Opacity;
        var cycle = new Animation {
            Duration = TimeSpan.FromMilliseconds(2080),
            Children = {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Visual.OpacityProperty, opacity) } },
                new KeyFrame { Cue = new Cue(0.5), Setters = { new Setter(Visual.OpacityProperty, opacity * 0.65) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Visual.OpacityProperty, opacity) } }
            }
        };
        return cycle.RunAsync(host, cancellationToken);
    }
}
