using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>检查子模块退出监听后订阅数是否恢复。</summary>
public static class SubscriptionCountExample {
    /// <summary>预期返回“0 → 1 → 0”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        using var module = ExampleServices.CreateModule(root);
        var diagnostics = root.GetRequiredService<MessagePipeDiagnosticsInfo>();
        var subscriber = module.GetRequiredService<ISubscriber<string>>();

        // 统计覆盖整个 Host。实际应用可能已有订阅，比较操作前后的差值即可。
        var before = diagnostics.SubscribeCount;
        int listening;
        using (subscriber.Subscribe(_ => { })) {
            listening = diagnostics.SubscribeCount;
        }
        return $"{before} → {listening} → {diagnostics.SubscribeCount}";
    }
}
