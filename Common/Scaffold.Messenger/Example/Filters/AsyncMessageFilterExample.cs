using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>异步处理前剔除空条码并清理空格。</summary>
public static class AsyncMessageFilterExample {
    private sealed class CleanBarcode : AsyncMessageHandlerFilter<string> {
        public override ValueTask HandleAsync(string message, CancellationToken token,
            Func<string, CancellationToken, ValueTask> next) {
            token.ThrowIfCancellationRequested();
            // 跳过空白输入，其余消息清理后继续传递，并保留原调用的取消令牌。
            return string.IsNullOrWhiteSpace(message) ? ValueTask.CompletedTask : next(message.Trim(), token);
        }
    }

    /// <summary>预期返回“SN-42”。</summary>
    public static async Task<string> RunAsync(CancellationToken cancellationToken = default) {
        using var root = ExampleServices.CreateRoot();
        var publisher = root.GetRequiredService<IAsyncPublisher<string>>();
        var subscriber = root.GetRequiredService<IAsyncSubscriber<string>>();
        using var output = new StringWriter();
        using var subscription = subscriber.Subscribe(async (code, token) => {
            await output.WriteAsync(code.AsMemory(), token);
        }, new CleanBarcode());
        await publisher.PublishAsync("   ", cancellationToken);
        await publisher.PublishAsync(" SN-42 ", cancellationToken);
        return output.ToString();
    }
}
