using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.DependencyInjection.Background;

public static class BackgroundWorkExtensions {
    public static IServiceCollection AddBackgroundWork(this IServiceCollection serviceCollection, int capacity = 1024) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        if (serviceCollection.Any(entry => !entry.IsKeyedService && entry.ServiceType == typeof(BackgroundWorkQueue)))
            return serviceCollection;
        var sharedQueue = ServiceDescriptor.Singleton<IBackgroundWorkQueue>(services => services.GetRequiredService<BackgroundWorkQueue>());
        serviceCollection.TryAddSingleton<BackgroundWorkQueue>(_ => new BackgroundWorkQueue(capacity));
        serviceCollection.AddHostShared(sharedQueue);
        serviceCollection.AddHostedService<BackgroundWork>();
        return serviceCollection;
    }
}

internal sealed class BackgroundWork(BackgroundWorkQueue queue, ILogger<BackgroundWork> logger) : BackgroundService {
    private int _disposed;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        try {
            while (await queue.DequeueAsync(stoppingToken).ConfigureAwait(false) is { } item) {
                await queue.Dispatch.DispatchAsync(item.Run, item.Token, item.CancelOnStop ? stoppingToken : default,
                    (work, _) => RunItemAsync(item, work, stoppingToken)).ConfigureAwait(false);
            }
        } finally {
            queue.Close();
            await queue.Dispatch.DrainAsync().ConfigureAwait(false);
        }
    }

    /// <summary>处理一项已取得执行名额的工作或资源申请错误，并完成入队时返回的任务。</summary>
    /// <param name="item">原队列项，保留取消选项和完成信号。</param>
    /// <param name="work">已准备的业务委托，申请失败时用于传递原始错误。</param>
    /// <param name="stoppingToken">服务停止信号，仅在该项要求停机取消时加入业务令牌。</param>
    private async Task RunItemAsync(BackgroundWorkQueue.WorkItem item, Func<CancellationToken, Task> work,
        CancellationToken stoppingToken) {
        try {
            using var linked = item.CancelOnStop && item.Token.CanBeCanceled
                ? CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, item.Token) : null;
            var token = linked?.Token ?? (item.CancelOnStop ? stoppingToken : item.Token);
            token.ThrowIfCancellationRequested();
            await work(token).ConfigureAwait(false);
            item.Completion.TrySetResult();
        } catch (OperationCanceledException canceled) {
            item.Completion.TrySetCanceled(canceled.CancellationToken);
        } catch (Exception error) {
            item.Completion.TrySetException(error);
            WorkerLog.TryWrite(() => logger.LogError(error, "后台任务执行失败。"));
        }
    }

    public override Task StopAsync(CancellationToken cancellationToken) {
        queue.Close();
        return base.StopAsync(cancellationToken);
    }

    public override void Dispose() {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        queue.Close();
        base.Dispose();
    }
}
