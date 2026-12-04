using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.DependencyInjection.Background;

public static class BackgroundWorkExtensions {
    public static IServiceCollection UseBackgroundWork(this IServiceCollection serviceCollection, int capacity = 1024) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        if (serviceCollection.Any(entry => !entry.IsKeyedService && entry.ServiceType == typeof(BackgroundWorkQueue)))
            return serviceCollection;
        var sharedQueue = ServiceDescriptor.Singleton<IBackgroundWorkQueue>(services => services.GetRequiredService<BackgroundWorkQueue>());
        SharedServiceCollection.Instance.Register(sharedQueue);
        serviceCollection.TryAddSingleton<BackgroundWorkQueue>(_ => new BackgroundWorkQueue(capacity));
        serviceCollection.Add(sharedQueue);
        serviceCollection.AddHostedService<BackgroundWork>();
        return serviceCollection;
    }
}

internal sealed class BackgroundWork(BackgroundWorkQueue queue, ILogger<BackgroundWork> logger) : BackgroundService {
    private int _disposed;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        try {
            while (await queue.DequeueAsync(stoppingToken).ConfigureAwait(false) is { } item) {
                try {
                    using var linked = item.CancelOnStop && item.Token.CanBeCanceled
                        ? CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, item.Token) : null;
                    var token = linked?.Token ?? (item.CancelOnStop ? stoppingToken : item.Token);
                    token.ThrowIfCancellationRequested();
                    await item.Run(token).ConfigureAwait(false);
                    item.Completion.TrySetResult();
                } catch (OperationCanceledException canceled) {
                    item.Completion.TrySetCanceled(canceled.CancellationToken);
                } catch (Exception error) {
                    item.Completion.TrySetException(error);
                    logger.LogError(error, "后台任务执行失败。");
                }
            }
        } finally { queue.Close(); }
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
