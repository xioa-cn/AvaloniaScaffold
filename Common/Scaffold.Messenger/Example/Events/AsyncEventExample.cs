using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>在单次导出结束时异步写入文件名。</summary>
public static class AsyncEventExample {
    /// <summary>预期返回“报表.csv”。</summary>
    public static async Task<string> RunAsync(CancellationToken cancellationToken = default) {
        using var root = ExampleServices.CreateRoot();
        var factory = root.GetRequiredService<EventFactory>();
        var (publisher, subscriber) = factory.CreateAsyncEvent<string>();
        // 发布者负责这组事件的生命周期。导出结束后释放发布者，同时释放订阅句柄。
        using var lifetime = publisher;
        using var output = new StringWriter();
        using var subscription = subscriber.Subscribe(async (fileName, token) => {
            await output.WriteAsync(fileName.AsMemory(), token);
        });
        await publisher.PublishAsync("报表.csv", cancellationToken);
        return output.ToString();
    }
}
