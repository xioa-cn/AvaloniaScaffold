using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>新打开的看板立即显示最新设备状态。</summary>
public static class BufferedPublishExample {
    /// <summary>预期返回“运行中 → 暂停”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        var publisher = root.GetRequiredService<IBufferedPublisher<string>>();
        publisher.Publish("待机");
        publisher.Publish("运行中");

        // 即使模块在发布后才创建，订阅时也会立即收到最后一个值。
        using var panel = ExampleServices.CreateModule(root);
        var history = new List<string>();
        var subscriber = panel.GetRequiredService<IBufferedSubscriber<string>>();
        using var subscription = subscriber.Subscribe(history.Add);
        publisher.Publish("暂停"); // 后续变化也会正常送达。
        return string.Join(" → ", history);
    }
}
