using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>给异步查询结果附加工单编号。</summary>
public static class AsyncRequestFilterExample {
    public sealed record Query(string OrderNumber);

    private sealed class IncludeOrderNumber : AsyncRequestHandlerFilter<Query, string> {
        public override async ValueTask<string> InvokeAsync(Query request, CancellationToken token,
            Func<Query, CancellationToken, ValueTask<string>> next) {
            var status = await next(request, token);
            return $"[{request.OrderNumber}] {status}";
        }
    }

    [AsyncRequestHandlerFilter(typeof(IncludeOrderNumber))]
    private sealed class StatusReader : IAsyncRequestHandlerCore<Query, string> {
        public ValueTask<string> InvokeAsync(Query request, CancellationToken cancellationToken) {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(request.OrderNumber == "WO-7" ? "已完工" : "未找到");
        }
    }

    /// <summary>预期返回“[WO-7] 已完工”。</summary>
    public static async Task<string> RunAsync(CancellationToken cancellationToken = default) {
        using var root = ExampleServices.CreateRoot();
        using var module = ExampleServices.CreateModule(root, services => {
            services.AddTransient<IncludeOrderNumber>();
            services.AddScoped<IAsyncRequestHandlerCore<Query, string>, StatusReader>();
        });
        using var scope = module.CreateScope();
        // 解析外层处理器才能经过过滤器，直接调用 Core 会绕过过滤步骤。
        var handler = scope.ServiceProvider.GetRequiredService<IAsyncRequestHandler<Query, string>>();
        return await handler.InvokeAsync(new("WO-7"), cancellationToken);
    }
}
