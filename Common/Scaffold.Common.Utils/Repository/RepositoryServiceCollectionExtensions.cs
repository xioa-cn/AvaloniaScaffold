using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Scaffold.Common.Utils.Repository.Domain;
using Scaffold.Common.Utils.Repository.Infrastructure;

namespace Scaffold.Common.Utils.Repository;

/// <summary>按上下文类型注册数据库、泛型仓储及工作单元，支持同一容器使用多个数据库。</summary>
public static class RepositoryServiceCollectionExtensions {
    private sealed class Registrar<TContext>(IServiceCollection services) : IEntityTypeVisitor where TContext : AppDbContext {
        public void Visit<T>() where T : class, new() => services.AddRepository<TContext,T>();
    }
    /// <summary>以 Scoped 生命周期注册仓储体系，同一作用域内共用一个 TContext 实例。</summary>
    /// <typeparam name="TContext">继承 AppDbContext 的具体上下文。</typeparam>
    /// <param name="services">当前根容器或模块容器的服务集合。</param>
    /// <param name="configure">配置数据库提供程序及连接，不在此处执行迁移。</param>
    /// <returns>传入的服务集合。</returns>
    /// <remarks>
    /// 不同 TContext 可分别注册；同一 TContext 不允许重复注册。
    /// 仓储通过 IRepository&lt;TContext, T&gt; 解析，工作单元通过 IUnitOfWork&lt;TContext&gt; 解析。
    /// 不注册无类型的 AppDbContext 别名，避免多个数据库之间发生覆盖。
    /// 桌面 ViewModel 应通过 IServiceScopeFactory 为每次业务操作创建作用域，避免从根容器长期持有仓储。
    /// 独立模块容器需各自注册，禁止把 DbContext 或仓储加入 SharedServiceCollection 单例共享集合。
    /// </remarks>
    public static IServiceCollection AddRepositories<TContext>(this IServiceCollection services,
        Func<IServiceProvider,TContext> configure, Action<IEntityTypeVisitor>? visitEntities = null) where TContext : AppDbContext {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        if (typeof(TContext).IsAbstract)
            throw new ArgumentException("仓储上下文必须是可实例化的具体类型。", nameof(TContext));
        if (services.Any(descriptor => !descriptor.IsKeyedService &&
            (descriptor.ServiceType == typeof(TContext) || descriptor.ServiceType == typeof(IUnitOfWork<TContext>))))
            throw new InvalidOperationException($"当前服务集合已注册 {typeof(TContext).Name} 或对应工作单元，请勿重复注册。");

        services.AddScoped(configure);
        services.AddScoped<IUnitOfWork<TContext>>(provider => new UnitOfWork<TContext>(provider.GetRequiredService<TContext>()));
        visitEntities?.Invoke(new Registrar<TContext>(services));
        return services;
    }

    /// <summary>为一个具体的上下文和实体注册仓储。Code First 生成器逐个调用本方法，避免运行时再拼装泛型类型。</summary>
    public static IServiceCollection AddRepository<TContext,T>(this IServiceCollection services)
        where TContext : AppDbContext where T : class, new() {
        services.TryAddScoped<IRepository<TContext,T>>(provider => new Repository<TContext,T>(provider.GetRequiredService<TContext>()));
        return services;
    }
}
