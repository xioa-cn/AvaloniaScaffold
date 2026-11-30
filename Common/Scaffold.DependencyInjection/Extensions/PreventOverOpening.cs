using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using Avalonia.Controls;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.DependencyInjection.Extensions;

public static class PreventOverOpening {
    private static readonly Dictionary<string, IDisposable> Instances = new();
    private static Action? _activate;
    private static bool _pending;

    /// <summary>
    /// 检测程序是否被多开 如果是多开则通知已经打开的程序显示出来 通过appKeyed检测 这里使用管道通讯来做 保持跨平台
    /// </summary>
    /// <param name="servicesCollection"></param>
    /// <param name="appKeyed"></param>
    /// <returns></returns>
    public static IServiceCollection DetectionPreventOverOpening(this IServiceCollection servicesCollection,
        string appKeyed) {
        ArgumentNullException.ThrowIfNull(servicesCollection);
        ArgumentException.ThrowIfNullOrWhiteSpace(appKeyed);
        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes($"{Environment.UserDomainName}\0{Environment.UserName}\0{appKeyed}"));
        var name = "scaffold-" + Convert.ToHexString(hash.AsSpan(0, 16));
        lock (Instances) {
            if (Instances.ContainsKey(name)) return servicesCollection;
            var gate = TryAcquireInstance(name);
            if (gate != null) {
                try {
                    var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    Instances.Add(name, gate);
                    _ = ListenAsync(server);
                    return servicesCollection;
                }
                catch {
                    gate.Dispose();
                    throw;
                }
            }

        }

        using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        client.Connect(5000);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        client.WriteByte(1);
        var reply = new byte[1];
        if (client.ReadAsync(reply.AsMemory(), timeout.Token).AsTask().GetAwaiter().GetResult() != 1 || reply[0] != 1)
            throw new IOException("已有实例未确认窗口唤醒请求。");
        Environment.Exit(0);
        return servicesCollection;
    }

    private static IDisposable? TryAcquireInstance(string name) {
        if (OperatingSystem.IsWindows()) {
            var mutex = new Mutex(false, name, out var first);
            if (first) return mutex;
            mutex.Dispose();
            return null;
        }

        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.Create);
        if (!Path.IsPathFullyQualified(root)) throw new IOException("找不到当前用户的应用数据目录。");
        var directory = Directory.CreateDirectory(Path.Combine(root, "AvaloniaScaffold", "instances"));
        var path = Path.Combine(directory.FullName, name + ".lock");
        try {
            return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        } catch (IOException) when (File.Exists(path)) {
            return null;
        }
    }

    private static async Task ListenAsync(NamedPipeServerStream server) {
        using (server) {
            var message = new byte[1];
            while (true) {
                await server.WaitForConnectionAsync().ConfigureAwait(false);
                try {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    if (await server.ReadAsync(message.AsMemory(), timeout.Token).ConfigureAwait(false) != 1 ||
                        message[0] != 1) continue;
                    lock (Instances) {
                        if (_activate == null) _pending = true;
                        else _activate();
                    }

                    await server.WriteAsync(message.AsMemory(), timeout.Token).ConfigureAwait(false);
                }
                catch (IOException) {
                }
                catch (OperationCanceledException) {
                }
                finally {
                    server.Disconnect();
                }
            }
        }
    }

    internal static void AttachWindow(Window window) {
        lock (Instances) {
            if (Instances.Count == 0) return;
            _activate = () => Dispatcher.UIThread.Post(() => {
                if (!window.IsVisible) window.Show();
                if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                window.Activate();
            });
            if (_pending) {
                _pending = false;
                _activate();
            }
        }
    }
}
