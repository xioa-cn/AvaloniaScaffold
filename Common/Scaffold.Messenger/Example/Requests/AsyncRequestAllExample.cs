using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>异步汇总两个仓库的库存。</summary>
public static class AsyncRequestAllExample {
    public sealed record StockQuery(string Code);
    public sealed record Stock(int Count);

    private sealed class Warehouse(int quantity) : IAsyncRequestHandlerCore<StockQuery, Stock> {
        public ValueTask<Stock> InvokeAsync(StockQuery request, CancellationToken cancellationToken) {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(new Stock(request.Code == "M001" ? quantity : 0));
        }
    }

    /// <summary>预期返回“合计 15 件”。</summary>
    public static async Task<string> RunAsync(CancellationToken cancellationToken = default) {
        using var root = ExampleServices.CreateRoot();
        using var module = ExampleServices.CreateModule(root, services => {
            // 两个仓库用相同的查询接口，各自返回库存。示例使用内存数据。
            services.AddScoped<IAsyncRequestHandlerCore<StockQuery, Stock>>(_ => new Warehouse(6));
            services.AddScoped<IAsyncRequestHandlerCore<StockQuery, Stock>>(_ => new Warehouse(9));
        });
        using var scope = module.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<IAsyncRequestAllHandler<StockQuery, Stock>>();
        // 两个查询互相独立，可以并行等待。共享非线程安全资源时可改用 Sequential。
        var results = await handler.InvokeAllAsync(new("M001"), AsyncPublishStrategy.Parallel, cancellationToken);
        return $"合计 {results.Sum(stock => stock.Count)} 件";
    }
}
