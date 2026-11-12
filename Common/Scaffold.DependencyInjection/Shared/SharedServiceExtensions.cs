using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.DependencyInjection.Shared;

public static class SharedServiceExtensions {
    /// <summary>
    /// 添加已经留存的共享服务
    /// </summary>
    /// <param name="serviceCollection"></param>
    /// <returns></returns>
    public static IServiceCollection AddSharedService(this IServiceCollection serviceCollection) {
        SharedServiceCollection.Instance.AddToParent(serviceCollection);
        return serviceCollection;
    }
}