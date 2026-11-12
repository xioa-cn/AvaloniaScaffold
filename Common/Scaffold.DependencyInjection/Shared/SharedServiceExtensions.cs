using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.DependencyInjection.Shared;

public static class SharedServiceExtensions {
    public static IServiceCollection AddSharedService(this IServiceCollection serviceCollection) {
        SharedServiceCollection.Instance.AddToParent(serviceCollection);
        return serviceCollection;
    }
}