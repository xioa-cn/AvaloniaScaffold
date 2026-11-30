using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Scaffold.Foundation.Views.Windows;

namespace ScaffoldStartup;

internal static class LocalTrayIcon {
    internal static WindowIcon Create(Application app) {
        var logo = new NavigationLogo();
        string[] keys = ["ScaffoldPrimaryColor", "ScaffoldPrimaryBrush", "ScaffoldOnSurfaceVariantBrush",
            "ScaffoldOnSurfaceVariantColor", "ScaffoldNavLogoEdgeCoreColor", "ScaffoldNavLogoFoldColor", "ScaffoldNavLogoSheenColor"];
        foreach (var key in keys) {
            if (app.TryFindResource(key, app.ActualThemeVariant, out var resource)) logo.Resources[key] = resource;
        }
        var size = new Size(64, 64);
        logo.Measure(size);
        logo.Arrange(new Rect(size));
        using var bitmap = new RenderTargetBitmap(new PixelSize(64, 64));
        bitmap.Render(logo);
        return new WindowIcon(bitmap);
    }

    internal static Func<Application, WindowIcon> Create(string filePath) {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        var path = Path.GetFullPath(filePath, AppContext.BaseDirectory);
        if (!string.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("托盘图标必须是 PNG 文件。", nameof(filePath));
        if (!File.Exists(path)) throw new FileNotFoundException("找不到托盘图标文件。", path);
        return _ => new WindowIcon(path);
    }
}