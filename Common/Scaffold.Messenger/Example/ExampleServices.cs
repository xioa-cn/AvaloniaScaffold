using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.Messenger.Example;

/// <summary>为每个示例创建独立容器，避免示例之间共享订阅或缓冲值。</summary>
internal static class ExampleServices {
    // 启动项目已经注册 Messenger。业务模块直接注入示例中的接口即可。
    public static ServiceProvider CreateRoot() => new ServiceCollection()
        .AddMessenger()
        .AddSharedService(new SharedServiceCollection())
        .BuildServiceProvider(validateScopes: true);

    // 这里直接调用与 BuildChildServiceProvider 相同的共享注册逻辑，方便独立运行和释放。
    // 模块可通过 configure 注册本地请求处理器和过滤器，消息核心仍由根容器管理。
    public static ServiceProvider CreateModule(IServiceProvider root, Action<IServiceCollection>? configure = null) {
        var services = new ServiceCollection();
        configure?.Invoke(services);
        root.GetRequiredService<SharedServiceCollection>().AddToChild(services, root);
        return services.BuildServiceProvider(validateScopes: true);
    }
}
