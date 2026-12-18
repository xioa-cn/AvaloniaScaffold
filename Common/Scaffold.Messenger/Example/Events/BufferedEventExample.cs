using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>给独立连接事件设置初始状态。</summary>
public static class BufferedEventExample {
    /// <summary>预期返回“未连接 → 已连接”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        var factory = root.GetRequiredService<EventFactory>();
        // 初始值会在第一次订阅时立即送达，无需额外发布一条初始化消息。
        var (publisher, subscriber) = factory.CreateBufferedEvent("未连接");
        using var lifetime = publisher;
        var states = new List<string>();
        using var subscription = subscriber.Subscribe(states.Add);
        publisher.Publish("已连接");
        return string.Join(" → ", states);
    }
}
