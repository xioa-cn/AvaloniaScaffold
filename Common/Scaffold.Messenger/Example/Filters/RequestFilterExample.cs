using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>在同步请求处理前校验数量。</summary>
public static class RequestFilterExample {
    public sealed record Receive(int Quantity);

    private sealed class CheckQuantity : RequestHandlerFilter<Receive, string> {
        public override string Invoke(Receive request, Func<Receive, string> next) =>
            request.Quantity <= 0 ? "数量无效" : next(request);
    }

    [RequestHandlerFilter(typeof(CheckQuantity))]
    private sealed class Receiver : IRequestHandlerCore<Receive, string> {
        public string Invoke(Receive request) => $"已接收 {request.Quantity} 件";
    }

    /// <summary>预期返回“数量无效、已接收 3 件”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        using var module = ExampleServices.CreateModule(root, services => {
            // 特性声明了过滤器的类型。关闭自动扫描后，还要在处理器所在模块显式注册它。
            services.AddTransient<CheckQuantity>();
            services.AddScoped<IRequestHandlerCore<Receive, string>, Receiver>();
        });
        using var scope = module.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<IRequestHandler<Receive, string>>();
        return $"{handler.Invoke(new(0))}、{handler.Invoke(new(3))}";
    }
}
