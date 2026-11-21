using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Scaffold.Foundation.Views.Windows;
using Scaffold.Mvvm.Desktops;

internal static class Program {
    [STAThread]
    public static void Main(string[] args) => AppBuilder.Configure<ProbeApp>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
}

public sealed class ProbeApp : Scaffold.Resources.App {
    public override void OnFrameworkInitializationCompleted() {
        var lifetime = (IClassicDesktopStyleApplicationLifetime)ApplicationLifetime!;
        var window = new MainWindow { Title = "Window resize measurement", Width = 420, Height = 400, WindowStartupLocation = WindowStartupLocation.CenterScreen };
        lifetime.MainWindow = window;
        window.Opened += async (_, _) => {
            try {
                await Task.Delay(500);
                using var desktop = new DesktopToplevel();
                desktop.Window(() => window);
                foreach (var size in new[] { new Size(1280,720), new Size(420,400), new Size(1280,720), new Size(420,400) }) {
                    var times = new List<double>();
                    var watch = Stopwatch.StartNew();
                    void Resized(object sender, WindowResizedEventArgs args) => times.Add(watch.Elapsed.TotalMilliseconds);
                    window.Resized += Resized;
                    await desktop.ChangeSizeAsync(size);
                    window.Resized -= Resized;
                    var gaps = times.Zip(times.Skip(1), (first, next) => next-first).Order().ToArray();
                    Console.WriteLine($"target={size} client={window.ClientSize} events={times.Count} elapsed={watch.ElapsedMilliseconds}ms maxGap={gaps.LastOrDefault():F1}ms");
                    if (window.ClientSize != size) throw new InvalidOperationException("Incorrect final client size");
                }
            } catch (Exception error) { Console.Error.WriteLine(error); Environment.ExitCode = 1; }
            finally { window.Close(); }
        };
        base.OnFrameworkInitializationCompleted();
    }
}
