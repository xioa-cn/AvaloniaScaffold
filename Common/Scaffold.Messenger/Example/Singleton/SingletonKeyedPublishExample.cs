using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>跨模块按产线编号广播停机原因。</summary>
public static class SingletonKeyedPublishExample {
    /// <summary>预期返回“一号线缺料”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        using var line = ExampleServices.CreateModule(root);
        using var panel = ExampleServices.CreateModule(root);
        var publisher = line.GetRequiredService<ISingletonPublisher<string, string>>();
        var subscriber = panel.GetRequiredService<ISingletonSubscriber<string, string>>();

        // 同一 Host 的模块共享单例通道，产线键决定消息发给哪个看板。
        var text = "";
        using var subscription = subscriber.Subscribe("L1", reason => text = $"一号线{reason}");
        publisher.Publish("L1", "缺料");
        publisher.Publish("L2", "检修");
        return text;
    }
}
