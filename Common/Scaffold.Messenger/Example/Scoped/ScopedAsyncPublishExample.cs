using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>在单次导入任务内异步报告进度。</summary>
public static class ScopedAsyncPublishExample {
    public sealed record Progress(int Percent);

    /// <summary>预期返回“10% → 100%”。</summary>
    public static async Task<string> RunAsync(CancellationToken cancellationToken = default) {
        using var root = ExampleServices.CreateRoot();
        using var job = root.CreateScope();
        var publisher = job.ServiceProvider.GetRequiredService<IScopedAsyncPublisher<Progress>>();
        var subscriber = job.ServiceProvider.GetRequiredService<IScopedAsyncSubscriber<Progress>>();
        var steps = new List<string>();
        using var subscription = subscriber.Subscribe((step, token) => {
            token.ThrowIfCancellationRequested();
            steps.Add($"{step.Percent}%");
            return ValueTask.CompletedTask;
        });

        // 在任务作用域释放前等待所有回调完成。下次导入创建新作用域，进度互不影响。
        await publisher.PublishAsync(new(10), cancellationToken);
        await publisher.PublishAsync(new(100), cancellationToken);
        return string.Join(" → ", steps);
    }
}
