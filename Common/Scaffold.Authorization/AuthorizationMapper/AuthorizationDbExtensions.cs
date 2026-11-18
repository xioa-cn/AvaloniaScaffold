using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Authorization.AuthorizationMapper;

public static class AuthorizationDbExtensions {
    public static IServiceCollection AddAuthorizationMapper(this IServiceCollection serviceCollection) {
        // serviceCollection.AddRepositories<AuthorizationDbContext>();


        return serviceCollection;
    }
}