using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;

namespace Scaffold.Mvvm.Desktops;

public sealed class WindowResizeMask : Border {
    private AdornerLayer? _layer;

    internal static WindowResizeMask? Attach(Window window) {
        if (window.Presenter is not { } host || AdornerLayer.GetAdornerLayer(host) is not { } layer ||
            !window.TryFindResource(nameof(WindowResizeMask), out var resource) ||
            resource is not IDataTemplate template || template.Build(null) is not WindowResizeMask mask) return null;

        mask.IsHitTestVisible = false;
        AdornerLayer.SetAdornedElement(mask, host);
        layer.Children.Add(mask);
        mask._layer = layer;
        return mask;
    }

    internal void Detach() {
        _layer?.Children.Remove(this);
        _layer = null;
        AdornerLayer.SetAdornedElement(this, null);
    }
}
