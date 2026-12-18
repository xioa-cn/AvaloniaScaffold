using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>异步读取工单首行。</summary>
public static class AsyncRequestExample {
    public sealed record ReadOrder(string Content);

    private sealed class OrderReader : IAsyncRequestHandlerCore<ReadOrder, string> {
        public async ValueTask<string> InvokeAsync(ReadOrder request, CancellationToken cancellationToken) {
            // 用内存文本模拟外部文件，示例运行时不访问磁盘。
            using var reader = new StringReader(request.Content);
            return await reader.ReadLineAsync(cancellationToken) ?? "空工单";
        }
    }

    /// <summary>预期返回“WO-1001”。</summary>
    public static async Task<string> RunAsync(CancellationToken cancellationToken = default) {
        using var root = ExampleServices.CreateRoot();
        using var module = ExampleServices.CreateModule(root, services =>
            services.AddScoped<IAsyncRequestHandlerCore<ReadOrder, string>, OrderReader>());
        using var scope = module.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<IAsyncRequestHandler<ReadOrder, string>>();
        // 取消令牌沿调用链传给实际读取操作。
        return await handler.InvokeAsync(new("WO-1001\n工件数量 20"), cancellationToken);
    }
}
