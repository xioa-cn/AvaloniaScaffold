using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.DependencyInjection.Extensions;

/// <summary>
/// 容器集合模型 获取对应的容器
/// </summary>
public static class ScaffoldDiCollection {
    private static IServiceProvider? _parentProvider;
    private static ConcurrentDictionary<string, IServiceProvider>? _childProviders;

    public static IServiceProvider? ServiceProvider(string? providerKeyed = null) {
        if (string.IsNullOrEmpty(providerKeyed)) {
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
        ArgumentNullException.ThrowIfNull(serviceCollection);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyed);
        var childProviders = _childProviders ??
            throw new InvalidOperationException("请先使用 BuildServiceProviderAndOpenChild 构建主容器，再构建子容器。");
        SharedServiceCollection.Instance.AddToChild(serviceCollection,ServiceProvider()!);
        var serviceProvider = serviceCollection.BuildServiceProvider();
        if (!childProviders.TryAdd(keyed, serviceProvider)) {
            serviceProvider.Dispose();
            throw new InvalidOperationException($"子容器 '{keyed}' 已存在，不能重复提交。");
        }
        
        return serviceProvider;
    }
}