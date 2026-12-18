using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>在一次校准中按轴编号异步记录结果。</summary>
public static class ScopedKeyedAsyncPublishExample {
    /// <summary>预期返回“X 轴校准完成”。</summary>
    public static async Task<string> RunAsync(CancellationToken cancellationToken = default) {
        using var root = ExampleServices.CreateRoot();
        using var module = ExampleServices.CreateModule(root);
        using var calibration = module.CreateScope();
        var services = calibration.ServiceProvider;
        var publisher = services.GetRequiredService<IScopedAsyncPublisher<string, string>>();
        var subscriber = services.GetRequiredService<IScopedAsyncSubscriber<string, string>>();
        using var report = new StringWriter();

        // 同一次校准中的各轴共享作用域，用键筛选要写入报告的轴。
        using var subscription = subscriber.Subscribe("X", async (status, token) => {
            await report.WriteAsync($"X 轴{status}".AsMemory(), token);
        });
        await publisher.PublishAsync("Y", "正在校准", cancellationToken);
        await publisher.PublishAsync("X", "校准完成", cancellationToken);
        return report.ToString();
    }
}
