using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Scaffold.Mvvm.Desktops;

public sealed record TrayPathIcon(string Data, IBrush? Fill, IPen? Stroke = null);

public static class AppTrayIconExtensions {
    public static AppBuilder UseAppTrayIcon(this AppBuilder builder, NativeMenu? menu = null,
        Control? contentControl = null) =>
        Register(builder, null, menu, contentControl);

    public static AppBuilder UseThemedAppTrayIcon(this AppBuilder builder, Func<Application, WindowIcon> createIcon,
        NativeMenu? menu = null, Control? contentControl = null) =>
        Register(builder, createIcon ?? throw new ArgumentNullException(nameof(createIcon)), menu, contentControl);

    public static AppBuilder UseAppTrayIcon(this AppBuilder builder, object icon, NativeMenu? menu = null,
        Control? contentControl = null) =>
        Register(builder, icon, menu, contentControl);

    /// <summary>
    /// 使用桌面图标
    /// </summary>
    /// <param name="builder"></param>
    /// <param name="icon">图标</param>
    /// <param name="contentControl">可选托盘面板；为 null 时只显示默认菜单。</param>
    /// <returns></returns>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public static AppBuilder UseAppTrayIcon(this AppBuilder builder, object icon, Control? contentControl) {
        return Register(builder, icon, null, contentControl);
    }

    private static AppBuilder Register(AppBuilder builder, object? icon, NativeMenu? menu, Control? content) {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AfterSetup(config => {
            if (config.Instance is not
                { ApplicationLifetime: IClassicDesktopStyleApplicationLifetime desktop } app) return;
            var applicationName = app.GetObservable(Application.NameProperty);
            Window? panel = null;

            void ShowMain() {
                if (desktop.MainWindow is not { } window) return;
                if (!window.IsVisible) window.Show();
                if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                window.Activate();
            }

            void ShowPanel() {
                if (panel == null) {
                    panel = new Window { Content = content, SizeToContent = SizeToContent.WidthAndHeight };
                    var titleBinding = panel.Bind(Window.TitleProperty, applicationName);
                    panel.Closed += (_, _) => {
                        titleBinding.Dispose();
                        panel!.Content = null;
                        panel = null;
                    };
                    if (desktop.MainWindow is { } owner) panel.Show(owner);
                    else panel.Show();
                }

                if (panel.WindowState == WindowState.Minimized) panel.WindowState = WindowState.Normal;
                panel.Activate();
            }

            var trayMenu = menu ?? new NativeMenu();

            NativeMenuItem AddItem(string header, Action action) {
                var item = new NativeMenuItem(header);
                item.Click += (_, _) => action();
                trayMenu.Items.Add(item);
                return item;
            }

            if (menu == null) AddItem("显示主窗口", ShowMain);
            var panelItem = content != null ? AddItem("打开托盘面板", ShowPanel) : null;
            if (menu == null) {
                trayMenu.Items.Add(new NativeMenuItemSeparator());
                AddItem("退出", () => desktop.TryShutdown());
            }

            var factory = icon as Func<Application, WindowIcon>;
            var tray = new TrayIcon
                { Icon = factory?.Invoke(app) ?? ResolveIcon(icon, desktop.MainWindow), Menu = trayMenu };
            var toolTipBinding = tray.Bind(TrayIcon.ToolTipTextProperty, applicationName);
            var queued = false;
            var disposed = false;

            void Refresh<TEventArgs>(object? sender, TEventArgs args) {
                if (queued || disposed) return;
                queued = true;
                Dispatcher.UIThread.Post(() => {
                    queued = false;
                    if (!disposed) tray.Icon = factory!(app);
                }, DispatcherPriority.Background);
            }

            if (factory != null) {
                app.ActualThemeVariantChanged += Refresh;
                app.ResourcesChanged += Refresh;
            }

            tray.Clicked += (_, _) => ShowMain();
            var icons = TrayIcon.GetIcons(app);
            if (icons == null) TrayIcon.SetIcons(app, icons = new TrayIcons());
            icons.Add(tray);
            desktop.Exit += (_, _) => {
                disposed = true;
                toolTipBinding.Dispose();
                app.ActualThemeVariantChanged -= Refresh;
                app.ResourcesChanged -= Refresh;
                icons.Remove(tray);
                tray.Dispose();
                if (menu != null && panelItem != null) menu.Items.Remove(panelItem);
            };
        });
    }

    private static WindowIcon ResolveIcon(object? icon, Window? main) {
        switch (icon) {
            case WindowIcon existing: return existing;
            case TrayPathIcon pathIcon:
                return RenderPath(Geometry.Parse(pathIcon.Data), pathIcon.Fill, pathIcon.Stroke);
            case Geometry geometry: return RenderPath(geometry, Brushes.Indigo, null);
            case Bitmap bitmap: return new WindowIcon(bitmap);
            case Stream stream: return new WindowIcon(stream);
            case string path
                when !path.StartsWith("avares://", StringComparison.OrdinalIgnoreCase): return new WindowIcon(path);
            case string asset: return ResolveIcon(new Uri(asset), main);
            case Uri uri when uri.IsFile: return new WindowIcon(uri.LocalPath);
            case Uri uri:
                using (var resource = AssetLoader.Open(uri)) return new WindowIcon(resource);
            case null when main?.Icon is { } existing: return existing;
            case null:
                using (var image = new RenderTargetBitmap(new PixelSize(32, 32))) {
                    using (var drawing = image.CreateDrawingContext()) {
                        drawing.DrawEllipse(Brushes.Indigo, null, new Point(16, 16), 15, 15);
                        drawing.DrawRectangle(Brushes.White, null, new Rect(8, 10, 16, 3));
                        drawing.DrawRectangle(Brushes.White, null, new Rect(8, 16, 11, 3));
                    }

                    return new WindowIcon(image);
                }
            default:
                throw new ArgumentException("图标须为 TrayPathIcon、Geometry、WindowIcon、Bitmap、Stream、资源 URI 或文件路径。",
                    nameof(icon));
        }
    }

    private static WindowIcon RenderPath(Geometry geometry, IBrush? fill, IPen? stroke) {
        if (fill == null && stroke == null) throw new ArgumentException("路径图标至少需要填充或描边。");
        var bounds = stroke == null ? geometry.Bounds : geometry.GetRenderBounds(stroke);
        if (bounds.Width <= 0 || bounds.Height <= 0) throw new ArgumentException("路径图标没有可绘制的区域。");
        var scale = 28 / Math.Max(bounds.Width, bounds.Height);
        using var image = new RenderTargetBitmap(new PixelSize(32, 32));
        using (var drawing = image.CreateDrawingContext())
        using (drawing.PushTransform(new Matrix(scale, 0, 0, scale, 16 - bounds.Center.X * scale,
                   16 - bounds.Center.Y * scale)))
            drawing.DrawGeometry(fill, stroke, geometry);
        return new WindowIcon(image);
    }
}