using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>看板只显示指定工位的计数。</summary>
public static class KeyedPublishExample {
    public sealed record CountChanged(int Count);

    /// <summary>预期返回“已完成 8 件”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        using var panel = ExampleServices.CreateModule(root);
        var publisher = root.GetRequiredService<IPublisher<string, CountChanged>>();
        var subscriber = panel.GetRequiredService<ISubscriber<string, CountChanged>>();

        // 第一个类型参数是工位编号。订阅和发布使用同一个键才能收到消息。
        var count = 0;
        using var subscription = subscriber.Subscribe("装配", message => count = message.Count);
        publisher.Publish("装配", new(8));
        publisher.Publish("包装", new(12)); // 不会覆盖装配工位的计数。
        return $"已完成 {count} 件";
    }
}
