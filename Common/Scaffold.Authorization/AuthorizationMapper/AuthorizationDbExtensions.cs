using Microsoft.Extensions.DependencyInjection;
using Scaffold.Authorization.AuthorizationMapper.Mapper;
using Scaffold.Authorization.AuthorizationMapper.Repositories;
using Scaffold.Authorization.AuthorizationMapper.Services;
using Scaffold.Common.Utils.Repository.Domain;
using Scaffold.Common.Utils.Repository;
using Scaffold.Configuration.Settings;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.Authorization.AuthorizationMapper;

/// <summary>把授权数据库接入应用的依赖注入容器。</summary>
public static class AuthorizationDbExtensions {
    /// <summary>在父容器及每个模块子容器中分别注册授权服务；每个作用域独立创建上下文和工作单元。</summary>
    public static IServiceCollection AddAuthorizationMapperWithChildren(this IServiceCollection services,
        Func<IServiceProvider, AuthorizationSetting> connectionStringFactory) {
        var registrations = new ServiceCollection().AddAuthorizationMapper(connectionStringFactory);
        foreach (var descriptor in registrations) {
            SharedServiceCollection.Instance.RegisterChild(descriptor);
            services.Add(descriptor);
        }
        return services;
    }

    /// <summary>先注册作用域上下文和工作单元，再用生成的方法逐个注册实体仓储。此方法不负责建表。</summary>
    /// <param name="serviceCollection">实际解析授权仓储的服务集合。</param>
    /// <param name="connectionString">默认打开 authorization.db；测试时可传入独立的临时库。</param>
    public static IServiceCollection AddAuthorizationMapper(this IServiceCollection serviceCollection,
        string connectionString = "Data Source=authorization.db") =>
        serviceCollection.AddAuthorizationMapper(_ => new AuthorizationSetting { ConnectionString = connectionString });


    /// <summary>
    /// 在当前作用域首次创建授权上下文时，通过配置工厂获取连接字符串。
    /// </summary>
    public static IServiceCollection AddAuthorizationMapper(this IServiceCollection serviceCollection,
        Func<IServiceProvider, AuthorizationSetting> connectionStringFactory) {
        ArgumentNullException.ThrowIfNull(connectionStringFactory);
        return serviceCollection
            .AddScoped<AuthorizationUserService>()
            .AddScoped<IButtonPermissionRepository>(provider => new ButtonPermissionRepository(provider.GetRequiredService<AuthorizationDbContext>()))
            .AddScoped<IAuthorizationGradeService, AuthorizationGradeService>()
            .AddScoped<IAuthorizationPermissionService, AuthorizationPermissionService>()
            .AddScoped<IAuthorizationUserRepository>(provider =>
                new AuthorizationUserRepository(provider.GetRequiredService<AuthorizationDbContext>()))
            .AddScoped<IRepository<AuthorizationDbContext, AuthorizationUser>>(provider =>
                provider.GetRequiredService<IAuthorizationUserRepository>())
            .AddScoped<IAuthorizationGradeRepository>(provider =>
                new AuthorizationGradeRepository(provider.GetRequiredService<AuthorizationDbContext>()))
            .AddScoped<IRepository<AuthorizationDbContext, AuthorizationGrade>>(provider =>
                provider.GetRequiredService<IAuthorizationGradeRepository>())
            .AddRepositories(provider => {
                var connectionString = connectionStringFactory(provider)?.ConnectionString;
                if (string.IsNullOrWhiteSpace(connectionString))
                    throw new InvalidOperationException("未配置授权数据库连接字符串 Authorization:ConnectionString。");
                return new AuthorizationDbContext(connectionString);
            }, AuthorizationDbContext.VisitEntityTypes);
    }
}