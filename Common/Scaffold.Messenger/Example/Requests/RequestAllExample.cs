using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>一次请求执行多项开工检查。</summary>
public static class RequestAllExample {
    public sealed record StartCheck(int Stock, bool Ready);

    private sealed class MaterialCheck : IRequestHandlerCore<StartCheck, string> {
        public string Invoke(StartCheck request) => request.Stock > 0 ? "物料充足" : "缺料";
    }

    private sealed class MachineCheck : IRequestHandlerCore<StartCheck, string> {
        public string Invoke(StartCheck request) => request.Ready ? "设备就绪" : "设备未就绪";
    }

    /// <summary>预期返回“物料充足、设备就绪”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        // 同一请求可以有多个 Core。每个检查独立注册，调用方一次获取全部结果。
        using var module = ExampleServices.CreateModule(root, services => {
            services.AddScoped<IRequestHandlerCore<StartCheck, string>, MaterialCheck>();
            services.AddScoped<IRequestHandlerCore<StartCheck, string>, MachineCheck>();
        });
        using var scope = module.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<IRequestAllHandler<StartCheck, string>>();
        var results = handler.InvokeAll(new(Stock: 12, Ready: true));
        return string.Join("、", results);
    }
}
