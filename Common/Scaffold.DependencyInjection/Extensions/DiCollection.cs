using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.DependencyInjection.Extensions;

/// <summary>
/// 容器集合模型 获取对应的容器
/// </summary>
public static class ScaffoldDiCollection {
    private static IServiceProvider? _parentProvider;
    private static ConcurrentDictionary<string, IServiceProvider>? _childProviders;

    public static IServiceProvider? ServiceProvider(string? providerKeyed = null) {
        if (providerKeyed == null) {
            return _parentProvider;
        }

        if (_childProviders == null) {
            throw new InvalidOperationException(
                $"Should Use `BuildServiceProviderAndOpenChild` Build Provider");
        }

        return _childProviders[providerKeyed];
    }

    /// <summary>
    /// 构建容器 并 开启模块子容器收集
    /// </summary>
    /// <param name="serviceCollection"></param>
    /// <returns></returns>
    public static IServiceProvider BuildServiceProviderAndOpenChild(
        this IServiceCollection serviceCollection) {
        _childProviders = new ConcurrentDictionary<string, IServiceProvider>();
        return _parentProvider = serviceCollection.BuildServiceProvider();
    }

    public static IServiceProvider BuildChildServiceProvider(
        this ServiceCollection serviceCollection, string keyed) {
       var serviceProvider = serviceCollection.BuildServiceProvider();
       _childProviders?[keyed] = serviceProvider;
       return serviceProvider;
    }
}