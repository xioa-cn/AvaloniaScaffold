using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>异步加载最近一次配方并接收切换通知。</summary>
public static class BufferedAsyncPublishExample {
    /// <summary>预期返回“配方 A → 配方 B”。</summary>
    public static async Task<string> RunAsync(CancellationToken cancellationToken = default) {
        using var root = ExampleServices.CreateRoot();
        using var editor = ExampleServices.CreateModule(root);
        var publisher = editor.GetRequiredService<IBufferedAsyncPublisher<string>>();
        await publisher.PublishAsync("配方 A", cancellationToken);

        using var viewer = ExampleServices.CreateModule(root);
        var subscriber = viewer.GetRequiredService<IBufferedAsyncSubscriber<string>>();
        var loaded = new List<string>();
        // SubscribeAsync 会先等待缓冲值的处理完成，再返回可释放的订阅句柄。
        using var subscription = await subscriber.SubscribeAsync((name, token) => {
            token.ThrowIfCancellationRequested();
            loaded.Add(name);
            return ValueTask.CompletedTask;
        }, cancellationToken);
        await publisher.PublishAsync("配方 B", cancellationToken);
        return string.Join(" → ", loaded);
    }
}
