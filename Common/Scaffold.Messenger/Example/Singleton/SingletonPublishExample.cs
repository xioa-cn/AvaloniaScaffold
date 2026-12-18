using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>跨模块广播班次切换。</summary>
public static class SingletonPublishExample {
    /// <summary>预期返回“夜班”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        using var schedule = ExampleServices.CreateModule(root);
        using var dashboard = ExampleServices.CreateModule(root);
        var currentShift = "白班";
        var subscriber = dashboard.GetRequiredService<ISingletonSubscriber<string>>();
        using var subscription = subscriber.Subscribe(shift => currentShift = shift);

        // 单例通道有独立的消息核心，两端都要选用 ISingleton 接口。
        schedule.GetRequiredService<ISingletonPublisher<string>>().Publish("夜班");
        schedule.GetRequiredService<IPublisher<string>>().Publish("普通消息");
        return currentShift;
    }
}
