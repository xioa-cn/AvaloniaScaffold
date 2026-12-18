using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>异步恢复单个下载任务的进度。</summary>
public static class BufferedAsyncEventExample {
    /// <summary>预期返回“50% → 100%”。</summary>
    public static async Task<string> RunAsync(CancellationToken cancellationToken = default) {
        using var root = ExampleServices.CreateRoot();
        var factory = root.GetRequiredService<EventFactory>();
        var (publisher, subscriber) = factory.CreateBufferedAsyncEvent("0%");
        using var lifetime = publisher;
        await publisher.PublishAsync("50%", cancellationToken);

        // 打开进度窗口时，最新值已经替换初始值。只回放 50%，随后正常接收 100%。
        var states = new List<string>();
        using var subscription = await subscriber.SubscribeAsync((state, token) => {
            token.ThrowIfCancellationRequested();
            states.Add(state);
            return ValueTask.CompletedTask;
        }, cancellationToken);
        await publisher.PublishAsync("100%", cancellationToken);
        return string.Join(" → ", states);
    }
}
