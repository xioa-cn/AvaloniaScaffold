using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>多个作业作用域共用同一份异步日志订阅。</summary>
public static class SingletonAsyncPublishExample {
    /// <summary>预期返回“作业 A、作业 B”。</summary>
    public static async Task<string> RunAsync(CancellationToken cancellationToken = default) {
        using var root = ExampleServices.CreateRoot();
        using var log = ExampleServices.CreateModule(root);
        var subscriber = log.GetRequiredService<ISingletonAsyncSubscriber<string>>();
        var entries = new List<string>();
        using var subscription = subscriber.Subscribe((job, token) => {
            token.ThrowIfCancellationRequested();
            entries.Add(job);
            return ValueTask.CompletedTask;
        });

        // 每个作业有自己的作用域，释放作业作用域不会结束日志模块中的单例订阅。
        foreach (var name in new[] { "作业 A", "作业 B" }) {
            using var scope = root.CreateScope();
            var publisher = scope.ServiceProvider.GetRequiredService<ISingletonAsyncPublisher<string>>();
            await publisher.PublishAsync(name, cancellationToken);
        }
        return string.Join("、", entries);
    }
}
