using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>按物料编码同步查询名称。</summary>
public static class RequestExample {
    public sealed record FindMaterial(string Code);

    private sealed class MaterialLookup : IRequestHandlerCore<FindMaterial, string> {
        public string Invoke(FindMaterial request) => request.Code == "M001" ? "不锈钢螺母" : "未知物料";
    }

    /// <summary>预期返回“不锈钢螺母”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        // 自动扫描已关闭，显式注册 Core。由 MessagePipe 的 IRequestHandler 包装它并应用过滤器。
        using var module = ExampleServices.CreateModule(root, services =>
            services.AddScoped<IRequestHandlerCore<FindMaterial, string>, MaterialLookup>());
        using var scope = module.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<IRequestHandler<FindMaterial, string>>();
        return handler.Invoke(new("M001"));
    }
}
