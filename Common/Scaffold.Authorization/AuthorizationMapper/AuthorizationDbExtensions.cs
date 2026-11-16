using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Utils.Repository;

namespace Scaffold.Authorization.AuthorizationMapper;

public static class AuthorizationDbExtensions {
    public static IServiceCollection AddAuthorizationMapper(this IServiceCollection serviceCollection) {
        // serviceCollection.AddRepositories<AuthorizationDbContext>();


        return serviceCollection;
    }
}