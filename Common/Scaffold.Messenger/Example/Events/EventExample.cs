using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>为两个窗口创建互相独立的关闭事件。</summary>
public static class EventExample {
    /// <summary>预期返回“窗口 A 关闭”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        var factory = root.GetRequiredService<EventFactory>();
        var (first, firstEvents) = factory.CreateEvent<string>();
        using var firstLifetime = first;
        var (second, _) = factory.CreateEvent<string>();
        using var secondLifetime = second;

        // 每次 CreateEvent 都产生独立的发布订阅对。即使消息类型相同，窗口 B 也不会触发 A 的回调。
        var last = "";
        using var subscription = firstEvents.Subscribe(text => last = text);
        first.Publish("窗口 A 关闭");
        second.Publish("窗口 B 关闭");
        return last;
    }
}
