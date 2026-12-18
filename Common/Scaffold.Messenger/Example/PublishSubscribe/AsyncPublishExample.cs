using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>等待生产记录写入后再返回。</summary>
public static class AsyncPublishExample {
    public sealed record OrderFinished(string Number);

    /// <summary>预期返回“工单 A17 已完成”。</summary>
    public static async Task<string> RunAsync(CancellationToken cancellationToken = default) {
        using var root = ExampleServices.CreateRoot();
        using var module = ExampleServices.CreateModule(root);
        using var output = new StringWriter();
        var subscriber = module.GetRequiredService<IAsyncSubscriber<OrderFinished>>();
        using var subscription = subscriber.Subscribe(async (order, token) => {
            await output.WriteAsync($"工单 {order.Number} 已完成".AsMemory(), token);
        });

        // PublishAsync 等待所有异步回调。需要依次执行多个订阅者时可以指定 Sequential。
        var publisher = root.GetRequiredService<IAsyncPublisher<OrderFinished>>();
        await publisher.PublishAsync(new("A17"), AsyncPublishStrategy.Sequential, cancellationToken);
        return output.ToString();
    }
}
