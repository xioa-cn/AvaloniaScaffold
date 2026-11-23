using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;

namespace Scaffold.Mvvm.Desktops;

internal sealed class Win32ResizeBounds(nint handle, PixelRect initialBounds) {
    private PixelRect _last = initialBounds;
    private const uint NoActivateOrZOrderChange = 0x0010 | 0x0004;

    public static Win32ResizeBounds? TryCreate(Window window) {
        if (!OperatingSystem.IsWindows() || window.TryGetPlatformHandle() is not { HandleDescriptor: "HWND" } platform ||
            GetWindowRect(platform.Handle, out var rect) == 0) return null;
        return new(platform.Handle, new(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top));
    }

    public bool TryApply(int widthDelta, int heightDelta) => Move(BoundsFor(widthDelta, heightDelta));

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

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int SetWindowPos(nint handle, nint insertAfter, int left, int top, int width, int height, uint flags);
}
