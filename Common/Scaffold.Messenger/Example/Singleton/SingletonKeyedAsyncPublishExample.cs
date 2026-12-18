using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>按相机编号异步记录检测结果。</summary>
public static class SingletonKeyedAsyncPublishExample {
    /// <summary>预期返回“相机 2 检测合格”。</summary>
    public static async Task<string> RunAsync(CancellationToken cancellationToken = default) {
        using var root = ExampleServices.CreateRoot();
        using var vision = ExampleServices.CreateModule(root);
        var publisher = vision.GetRequiredService<ISingletonAsyncPublisher<string, string>>();
        var subscriber = root.GetRequiredService<ISingletonAsyncSubscriber<string, string>>();
        using var log = new StringWriter();

        // 根容器只记录 CAM-2，回调中的 token 来自对应的 PublishAsync 调用。
        using var subscription = subscriber.Subscribe("CAM-2", async (result, token) => {
            await log.WriteAsync($"相机 2 检测{result}".AsMemory(), token);
        });
        await publisher.PublishAsync("CAM-1", "异常", cancellationToken);
        await publisher.PublishAsync("CAM-2", "合格", cancellationToken);
        return log.ToString();
    }
}
