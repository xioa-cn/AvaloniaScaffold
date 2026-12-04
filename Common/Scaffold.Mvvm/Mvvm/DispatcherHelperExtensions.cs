using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Scaffold.DependencyInjection.Build;

namespace Scaffold.Mvvm.Mvvm;

public static class DispatcherHelperExtensions {
    /// <summary>为当前容器登记 UI 调度器初始化；BuildAvaloniaApp 在平台就绪后绑定 UI 线程。重复登记只生效一次。</summary>
    public static IServiceCollection AddDispatcherHelper(this IServiceCollection services) {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IAvaloniaAppBuilderSetup, DispatcherSetup>());
        return services;
    }

    private sealed class DispatcherSetup : IAvaloniaAppBuilderSetup {
        public void Configure(AppBuilder builder) => builder.AfterSetup(_ => DispatcherHelper.Initialize());
    }
}
