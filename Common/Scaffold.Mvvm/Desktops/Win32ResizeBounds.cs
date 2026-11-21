using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;

namespace Scaffold.Mvvm.Desktops;

internal sealed class Win32ResizeBounds(nint handle, PixelRect initialBounds) {
    private PixelRect _last = initialBounds;
    private PixelRect _surface, _visible;
    private bool _clipping;
    private const uint NoActivateOrZOrderChange = 0x0010 | 0x0004;

    public static Win32ResizeBounds? TryCreate(Window window) {
        if (!OperatingSystem.IsWindows() || window.TryGetPlatformHandle() is not { HandleDescriptor: "HWND" } platform ||
            GetWindowRect(platform.Handle, out var rect) == 0) return null;
        return new(platform.Handle, new(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top));
    }

    public bool TryApply(int widthDelta, int heightDelta) {
        var bounds = BoundsFor(widthDelta, heightDelta);
        if (!_clipping) return Move(bounds);
        if (_visible == bounds) return true;
        if (!Clip(bounds, _surface)) return false;
        _visible = bounds;
        return true;
    }

    public void BeginReveal(int widthDelta, int heightDelta) {
        var region = CreateRectRgn(0, 0, 0, 0);
        if (region == 0) return;
        var hasExistingRegion = GetWindowRgn(handle, region) != 0;
        DeleteObject(region);
        if (hasExistingRegion) return;
        _surface = BoundsFor(Math.Max(0, widthDelta), Math.Max(0, heightDelta));
        _visible = initialBounds;
        if (!Move(_surface)) return;
        _clipping = Clip(_visible, _surface);
        if (!_clipping) Move(initialBounds);
    }

    public void EndReveal() {
        if (!_clipping) return;
        _clipping = false;
        Move(_visible);
        SetWindowRgn(handle, 0, 1);
    }

    private bool Clip(PixelRect bounds, PixelRect surface) {
        var left = bounds.X - surface.X;
        var top = bounds.Y - surface.Y;
        var region = CreateRectRgn(left, top, left + bounds.Width, top + bounds.Height);
        if (region == 0) return false;
        if (SetWindowRgn(handle, region, 1) != 0) return true;
        DeleteObject(region);
        return false;
    }

    private PixelRect BoundsFor(int widthDelta, int heightDelta) => new(initialBounds.X - widthDelta / 2,
            initialBounds.Y - heightDelta / 2, initialBounds.Width + widthDelta,
            initialBounds.Height + heightDelta);

    private bool Move(PixelRect bounds) {
        if (bounds == _last) return true;
        if (SetWindowPos(handle, 0, bounds.X, bounds.Y, bounds.Width, bounds.Height, NoActivateOrZOrderChange) == 0) return false;
        _last = bounds;
        return true;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetWindowRect(nint handle, out Rect rect);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern nint CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern int DeleteObject(nint region);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetWindowRgn(nint handle, nint region);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int SetWindowRgn(nint handle, nint region, int redraw);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int SetWindowPos(nint handle, nint insertAfter, int left, int top, int width, int height, uint flags);
}
