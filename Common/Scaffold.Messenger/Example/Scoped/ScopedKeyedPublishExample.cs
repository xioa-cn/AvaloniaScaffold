using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>按批次和工位隔离条码。</summary>
public static class ScopedKeyedPublishExample {
    /// <summary>预期返回“条码 A01”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        using var batchA = root.CreateScope();
        using var batchB = root.CreateScope();
        var publisher = batchA.ServiceProvider.GetRequiredService<IScopedPublisher<string, string>>();
        var subscriber = batchA.ServiceProvider.GetRequiredService<IScopedSubscriber<string, string>>();
        var barcode = "";
        using var subscription = subscriber.Subscribe("入口", value => barcode = value);

        // 作用域和键都匹配才能送达。下面只有第一条消息符合条件。
        publisher.Publish("入口", "A01");
        publisher.Publish("出口", "A02");
        batchB.ServiceProvider.GetRequiredService<IScopedPublisher<string, string>>().Publish("入口", "B01");
        return $"条码 {barcode}";
    }
}
