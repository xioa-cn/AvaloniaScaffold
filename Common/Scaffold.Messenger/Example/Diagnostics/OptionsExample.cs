using MessagePipe;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Messenger.Example;

/// <summary>在子模块查看根容器的消息配置。</summary>
public static class OptionsExample {
    /// <summary>预期返回“扫描关闭，普通通道 Singleton，请求 Scoped，异步策略 Parallel”。</summary>
    public static string Run() {
        using var root = ExampleServices.CreateRoot();
        using var module = ExampleServices.CreateModule(root);
        var options = module.GetRequiredService<MessagePipeOptions>();

        // AddMessenger 已显式注册各通道及其生命周期。运行中修改选项不能重建 DI 注册。
        // 自动扫描关闭时，业务处理器和特性引用的过滤器需要在对应模块注册。
        var scan = options.EnableAutoRegistration ? "扫描开启" : "扫描关闭";
        return $"{scan}，普通通道 {options.InstanceLifetime}，请求 {options.RequestHandlerLifetime}，异步策略 {options.DefaultAsyncPublishStrategy}";
    }
}
