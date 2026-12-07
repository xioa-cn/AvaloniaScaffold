using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.DependencyInjection.Extensions;

/// <summary>
/// 容器集合模型 获取对应的容器
/// </summary>
public static class ScaffoldDiCollection {
    private sealed class Directory(IServiceProvider root) : IAsyncDisposable {
        internal IServiceProvider Root => root;
        internal ConcurrentDictionary<string, ServiceProvider> Children { get; } = new();
        public async ValueTask DisposeAsync() {
            try {
                await Task.WhenAll(Children.Values.Select(child => child.DisposeAsync().AsTask()));
            } finally {
                Children.Clear();
            }
        }
    }
    private static readonly AsyncLocal<Directory?> Current = new();
    private sealed class Restore(Directory? previous) : IDisposable {
        public void Dispose() => Current.Value = previous;
    }

    public static IDisposable EnterHostContext(this IServiceProvider root) {
        var previous = Current.Value;
        Current.Value = root.GetRequiredService<Directory>();
        return new Restore(previous);
    }

    public static IServiceProvider? ServiceProvider(string? providerKeyed = null) {
        if (string.IsNullOrEmpty(providerKeyed)) {
            return Current.Value?.Root;
        }

        if (Current.Value is not { } directory) {
            throw new InvalidOperationException(
                $"Should Use `BuildServiceProviderAndOpenChild` Build Provider");
        }

        return directory.Children[providerKeyed];
    }

    /// <summary>
    /// 构建容器 并 开启模块子容器收集
    /// </summary>
    /// <param name="serviceCollection"></param>
    /// <returns></returns>
    public static IServiceProvider BuildServiceProviderAndOpenChild(
        this IServiceCollection serviceCollection) {
        serviceCollection.AddSingleton(provider => new Directory(provider));
        var root = serviceCollection.BuildServiceProvider();
        Current.Value = root.GetRequiredService<Directory>();
        return root;
    }

    /// <summary>用已有的服务注册构建 Host，并将其根容器作为模块子容器解析共享服务的来源。</summary>
    /// <remarks>本方法只准备子容器登记表，不创建子容器，也不启动后台服务。
    /// 调用方应在桌面循环前启动 Host，退出时先停止再释放；模块不需要自行启停执行器。</remarks>
    /// <param name="services">桌面入口已配置好的服务集合，包括共享服务和托管服务。</param>
    /// <returns>由调用方管理生命周期的 Host；其 Services 就是模块系统使用的父容器。</returns>
    public static IHost BuildHostAndOpenChild(this IServiceCollection services) {
        var host = new HostBuilder().ConfigureServices((_, target) => {
            foreach (var descriptor in services) target.Add(descriptor);
            target.AddSingleton(provider => new Directory(provider));
        }).Build();
        return host;
    }

    public static IServiceProvider BuildChildServiceProvider(
        this ServiceCollection serviceCollection, string keyed) {
        ArgumentNullException.ThrowIfNull(serviceCollection);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyed);
        var directory = Current.Value ??
            throw new InvalidOperationException("请先使用 BuildServiceProviderAndOpenChild 构建主容器，再构建子容器。");
        directory.Root.GetRequiredService<SharedServiceCollection>().AddToChild(serviceCollection, directory.Root);
        var serviceProvider = serviceCollection.BuildServiceProvider();
        if (!directory.Children.TryAdd(keyed, serviceProvider)) {
            serviceProvider.Dispose();
            throw new InvalidOperationException($"子容器 '{keyed}' 已存在，不能重复提交。");
        }
        
        return serviceProvider;
    }
}