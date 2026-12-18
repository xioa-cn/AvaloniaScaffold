using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>仅接收超过温度上限的读数。</summary>
public static class MessageFilterExample {
    public sealed record Temperature(int Degrees);

    private sealed class OverLimit(int limit) : MessageHandlerFilter<Temperature> {
        public override void Handle(Temperature message, Action<Temperature> next) {
            // 调用 next 才会继续执行后面的过滤器和订阅回调。
            if (message.Degrees > limit) next(message);
        }
    }

    /// <summary>预期返回“81 ℃”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        var publisher = root.GetRequiredService<IPublisher<Temperature>>();
        var subscriber = root.GetRequiredService<ISubscriber<Temperature>>();
        var alarms = new List<string>();
        // 直接把过滤器实例传给当前订阅，其他订阅者仍可收到全部读数。
        using var subscription = subscriber.Subscribe(t => alarms.Add($"{t.Degrees} ℃"), new OverLimit(80));
        publisher.Publish(new(81));
        publisher.Publish(new(60));
        return string.Join("、", alarms);
    }
}
