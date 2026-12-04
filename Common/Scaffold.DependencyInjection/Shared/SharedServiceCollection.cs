using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.DependencyInjection.Shared;

/// <summary>
/// 管理父容器与子容器之间的共享服务注册，子容器使用父容器解析出的同一实例。
/// </summary>
/// <remarks>
/// 在构建父容器之前完成全部 Register 调用，然后调用 AddToParent。
/// 构建父容器后，可对多个尚未构建的子容器调用 AddToChild。
/// 模块静态构造函数中的注册必须在 AddToParent 之前触发，之后注册表将被封存。
/// 此单例服务于应用的一次父容器初始化，不支持重置；父容器应在所有子容器释放后再释放。
/// </remarks>
public sealed class SharedServiceCollection {
    /// <summary>
    /// 获取全局共享服务注册集合，由 CLR 静态初始化保证实例只创建一次。
    /// </summary>
    public static SharedServiceCollection Instance { get; } = new();

    // 注册信息与封存状态统一在锁内访问；锁不负责保护外部 IServiceCollection。
    private readonly List<ServiceDescriptor> _registrations = new();
    private readonly List<ServiceDescriptor> _childRegistrations = new();
    private readonly object _syncRoot = new();
    private bool _sealed;

    /// <summary>
    /// 创建独立的注册模板，可传给 AddSharedService 以隔离不同 Host 的共享配置。
    /// </summary>
    public SharedServiceCollection() {
    }

    internal SharedServiceCollection Snapshot() {
        lock (_syncRoot) {
            var registry = new SharedServiceCollection();
            registry._registrations.AddRange(_registrations);
            registry._childRegistrations.AddRange(_childRegistrations);
            return registry;
        }
    }

    /// <summary>
    /// 登记由父容器工厂创建的共享单例；此处只保存注册信息，不执行工厂。
    /// </summary>
    /// <typeparam name="TService">向容器公开的服务类型。</typeparam>
    /// <param name="factory">使用父容器服务提供器创建实例的工厂。</param>
    /// <returns>当前共享集合，支持链式调用。</returns>
    public SharedServiceCollection Register<TService>(Func<IServiceProvider, TService> factory)
        where TService : class {
        ArgumentNullException.ThrowIfNull(factory);
        return Register(ServiceDescriptor.Singleton(factory));
    }

    /// <summary>
    /// 登记调用方已创建的共享实例，其释放责任仍属于调用方。
    /// </summary>
    /// <typeparam name="TService">向容器公开的服务类型。</typeparam>
    /// <param name="instance">父容器和子容器共同使用的实例。</param>
    /// <returns>当前共享集合，支持链式调用。</returns>
    public SharedServiceCollection Register<TService>(TService instance) where TService : class {
        ArgumentNullException.ThrowIfNull(instance);
        return Register(ServiceDescriptor.Singleton(instance));
    }

    /// <summary>
    /// 登记带键的共享单例，子容器使用同一服务类型和键从父容器获取实例。
    /// </summary>
    /// <typeparam name="TService">向容器公开的服务类型。</typeparam>
    /// <param name="key">服务键，不能为 null。</param>
    /// <param name="factory">使用父容器服务提供器创建实例的工厂。</param>
    /// <returns>当前共享集合，支持链式调用。</returns>
    public SharedServiceCollection RegisterKeyed<TService>(object key, Func<IServiceProvider, TService> factory)
        where TService : class {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(factory);
        return Register(ServiceDescriptor.KeyedSingleton<TService>(key, (provider, _) => factory(provider)));
    }

    /// <summary>
    /// 登记共享服务描述，只接受 Singleton，且同一服务类型和键只能登记一次。
    /// </summary>
    /// <param name="registration">需要加入父容器的服务描述。</param>
    /// <returns>当前共享集合，支持链式调用。</returns>
    /// <exception cref="ArgumentException">服务生命周期不是 Singleton。</exception>
    /// <exception cref="InvalidOperationException">注册表已封存或注册重复。</exception>
    public SharedServiceCollection Register(ServiceDescriptor registration) {
        ArgumentNullException.ThrowIfNull(registration);
        if (registration.Lifetime != ServiceLifetime.Singleton) {
            throw new ArgumentException("跨容器共享服务必须注册为 Singleton。", nameof(registration));
        }
        if (registration.ServiceType.ContainsGenericParameters) {
            throw new ArgumentException("开放泛型不能解析为共享实例，请使用 RegisterChild 登记子容器本地服务。", nameof(registration));
        }
        lock (_syncRoot) {
            if (_sealed) {
                throw new InvalidOperationException("共享服务已经加入父容器，不能继续注册。");
            }
            if (_registrations.Concat(_childRegistrations).Any(existing => SameService(existing, registration))) {
                throw new InvalidOperationException($"共享服务 '{registration.ServiceType}' 的类型和键重复。");
            }
            _registrations.Add(registration);
        }
        return this;
    }

    /// <summary>登记仅在子容器创建的本地服务，可用于依赖共享单例的开放泛型适配器。</summary>
    /// <remarks>
    /// 此注册不加入父容器，也不共享适配器实例；服务按指定生命周期由各子容器创建和释放。
    /// 必须在 AddToParent 封存前登记，且不能与共享服务或其他子容器注册占用相同类型和键。
    /// </remarks>
    public SharedServiceCollection RegisterChild(ServiceDescriptor registration) {
        ArgumentNullException.ThrowIfNull(registration);
        lock (_syncRoot) {
            if (_sealed) {
                throw new InvalidOperationException("共享服务已经加入父容器，不能继续注册。");
            }
            if (_registrations.Concat(_childRegistrations).Any(existing => SameService(existing, registration))) {
                throw new InvalidOperationException($"子容器服务 '{registration.ServiceType}' 的类型和键重复。");
            }
            _childRegistrations.Add(registration);
        }
        return this;
    }

    /// <summary>
    /// 返回注册信息的只读快照，后续注册不会改变已返回的列表。
    /// </summary>
    /// <returns>当前全部共享服务的注册描述。</returns>
    public IReadOnlyList<ServiceDescriptor> RegisterInfos() {
        lock (_syncRoot) {
            // 不暴露内部可变列表，避免调用方绕过重复检查和封存限制。
            return Array.AsReadOnly(_registrations.ToArray());
        }
    }

    /// <summary>
    /// 将共享服务加入尚未构建的父容器注册集合，并封存共享注册表；只能调用一次。
    /// </summary>
    /// <param name="services">父容器的服务注册集合；调用期间不得并发修改。</param>
    /// <returns>传入的父容器服务集合。</returns>
    /// <remarks>父容器已包含同一个 ServiceDescriptor 对象时保留原注册，不重复添加。</remarks>
    /// <exception cref="InvalidOperationException">已封存，或父容器已有同类型、同键的其他服务描述。</exception>
    public IServiceCollection AddToParent(IServiceCollection services) {
        ArgumentNullException.ThrowIfNull(services);
        lock (_syncRoot) {
            if (_sealed) {
                throw new InvalidOperationException("共享服务已经加入父容器。");
            }
            // 先检查全部冲突，再添加注册，避免因冲突留下部分注册结果。
            EnsureNoConflicts(services, _registrations, allowSameDescriptor: true);
            foreach (var registration in _registrations) {
                if (!services.Contains(registration)) {
                    services.Add(registration);
                }
            }
            // 封存后，后续子容器共享的服务范围与父容器保持一致。
            _sealed = true;
        }
        return services;
    }

    /// <summary>
    /// 从父容器解析所有共享对象，以实例方式注册到尚未构建的子容器。
    /// </summary>
    /// <param name="services">子容器的服务注册集合；调用期间不得并发修改。</param>
    /// <param name="parentProvider">由 AddToParent 所接收的集合构建的父容器。</param>
    /// <returns>传入的子容器服务集合。</returns>
    /// <remarks>
    /// 不会自动继承父容器，也不会在子容器重新创建共享对象。
    /// 共享对象通过实例注册交给子容器，子容器不负责释放这些外部实例。
    /// RegisterChild 登记的本地服务另行加入子容器，由子容器负责创建和释放。
    /// 调用方应保证父容器存活，且后续不再覆盖共享服务的注册。
    /// </remarks>
    /// <exception cref="InvalidOperationException">尚未加入父容器、子容器注册冲突或父容器无法解析服务。</exception>
    public IServiceCollection AddToChild(IServiceCollection services, IServiceProvider parentProvider) {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(parentProvider);
        if (ReferenceEquals(this, Instance) && parentProvider.GetService<SharedServiceCollection>() is { } registry && !ReferenceEquals(this, registry))
            return registry.AddToChild(services, parentProvider);
        ServiceDescriptor[] registrations;
        ServiceDescriptor[] childRegistrations;
        lock (_syncRoot) {
            if (!_sealed) {
                throw new InvalidOperationException("请先调用 AddToParent 并构建父容器，再注册子容器共享服务。");
            }
            registrations = _registrations.ToArray();
            childRegistrations = _childRegistrations.ToArray();
        }
        // 在锁外解析，避免父容器创建服务时执行用户工厂并长时间持有注册表锁。
        EnsureNoConflicts(services, registrations.Concat(childRegistrations));
        // 先解析全部实例，再写入子容器；解析失败时不会留下部分子容器注册。
        // 保留 keyed 服务的键，使用实例描述而非子容器工厂，明确共享对象的释放归属。
        var instances = registrations.Select(registration => registration.IsKeyedService
            ? ServiceDescriptor.KeyedSingleton(registration.ServiceType, registration.ServiceKey,
                parentProvider.GetRequiredKeyedService(registration.ServiceType, registration.ServiceKey))
            : ServiceDescriptor.Singleton(registration.ServiceType,
                parentProvider.GetRequiredService(registration.ServiceType))).ToArray();
        foreach (var instance in instances) {
            services.Add(instance);
        }
        foreach (var registration in childRegistrations) {
            services.Add(registration);
        }
        return services;
    }

    /// <summary>
    /// 检查目标容器是否已包含同类型、同键的服务，避免共享注册被静默覆盖。
    /// </summary>
    /// <param name="services">待检查的目标容器注册集合。</param>
    /// <param name="registrations">准备加入的共享注册描述。</param>
    private static void EnsureNoConflicts(IServiceCollection services, IEnumerable<ServiceDescriptor> registrations,
        bool allowSameDescriptor = false) {
        foreach (var registration in registrations) {
            if (services.Any(existing => SameService(existing, registration) &&
                (!allowSameDescriptor || !ReferenceEquals(existing, registration)))) {
                throw new InvalidOperationException($"目标容器中已经注册服务 '{registration.ServiceType}' 及相同的键。");
            }
        }
    }

    /// <summary>
    /// 按服务类型、是否 keyed 及键值判断两个描述是否占用同一注册标识。
    /// </summary>
    /// <param name="first">第一个服务描述。</param>
    /// <param name="second">第二个服务描述。</param>
    /// <returns>两个服务描述的注册标识是否一致。</returns>
    private static bool SameService(ServiceDescriptor first, ServiceDescriptor second) =>
        first.ServiceType == second.ServiceType && first.IsKeyedService == second.IsKeyedService &&
        (!first.IsKeyedService || Equals(first.ServiceKey, second.ServiceKey));
}
