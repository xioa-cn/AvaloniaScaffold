using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>隔离两个编辑窗口的草稿。</summary>
public static class ScopedPublishExample {
    /// <summary>预期返回“窗口 A 的草稿”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        using var module = ExampleServices.CreateModule(root);
        using var first = module.CreateScope();
        using var second = module.CreateScope();

        // 每个窗口创建独立作用域，必须从对应作用域的 ServiceProvider 解析 Scoped 接口。
        var draft = "";
        var subscriber = first.ServiceProvider.GetRequiredService<IScopedSubscriber<string>>();
        using var subscription = subscriber.Subscribe(text => draft = text);
        first.ServiceProvider.GetRequiredService<IScopedPublisher<string>>().Publish("窗口 A 的草稿");
        second.ServiceProvider.GetRequiredService<IScopedPublisher<string>>().Publish("窗口 B 的草稿");
        return draft;
    }
}
