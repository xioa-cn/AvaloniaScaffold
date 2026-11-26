using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.DiProvider.Attributes;

namespace Scaffold.Mvvm.Navigation.Services;

/// <summary>显式的导航名称注册表，不扫描程序集、不反射构造类型。</summary>
public sealed class NavigationRegistry : INavigationService {
    private readonly Dictionary<string, Registration> _registrations = new(StringComparer.Ordinal);
    private readonly object _sync = new();
    private readonly List<Func<string, bool>> _accessRules = [];
    public void AddAccessRule(Func<string, bool> rule) {
        lock (_sync) _accessRules.Add(rule);
    }
    internal bool Allows(Uri target) {
        var name = target.OriginalString.Split('?', '#')[0];
        lock (_sync) return _accessRules.All(rule => rule(name));
    }

    internal PageRegistration[] GetModulePages() {
        lock (_sync) {
            return _registrations.Where(pair => pair.Value.ContainerName != null)
                .Select(pair => new PageRegistration(pair.Value.ContainerName!, pair.Key, pair.Value.ServiceKey))
                .OrderBy(page => page.Container).ThenBy(page => page.Target).ToArray();
        }
    }

    /// <inheritdoc />
    public void RegisterViewModel<TService, TPage, TViewModel>(string target, string? containerName = null,
        string? serviceKey = null, string? viewModelKey = null)
        where TService : class where TPage : Avalonia.Controls.Control, TService where TViewModel : class, IPageViewModel<TPage> {
        RegisterCore(target, provider => {
            var model = viewModelKey == null ? provider.GetRequiredService<TViewModel>() : provider.GetRequiredKeyedService<TViewModel>(viewModelKey);
            var binding = model as INavigationPageBinding;
            var page = binding == null && model.BindingPage is { } supplied ? supplied :
                (serviceKey == null ? provider.GetRequiredService<TService>() : provider.GetRequiredKeyedService<TService>(serviceKey)) as TPage
                ?? throw new InvalidOperationException($"路由 '{target}' 需要页面 {typeof(TPage)}。");
            return new PendingPage(page, () => {
                binding?.BindPage(page);
                if (!ReferenceEquals(model.BindingPage, page)) throw new InvalidOperationException($"{typeof(TViewModel)} 必须提供 BindingPage 或实现 INavigationPageBinding。");
                model.Initialize();
            });
        }, containerName, typeof(TPage), serviceKey, true);
    }

    private sealed record PendingPage(object View, Action Initialize);

    /// <inheritdoc />
    public void Register<TService, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>(
        string target, string? containerName = null, string? serviceKey = null)
        where TService : class
        where TImplementation : class, TService {
        Register(target, typeof(TImplementation), containerName, serviceKey, typeof(TService));
    }

    /// <summary>注册 DI 中已有的视图类型；containerName 指向现有模块容器，serviceKey 是该容器内的服务键。</summary>
    /// <param name="target">唯一导航路由名，与 RequestNavigate 的 URI 路径部分匹配，不能包含问号或井号。</param>
    /// <param name="viewType">实际页面类型，用于校验解析结果和查找可复用页面，不会反射构造未注册类型。</param>
    /// <param name="containerName">页面所在子容器的 ContainerName；null 按 ServiceProvider(null) 获取父容器，指定名称不存在时不回退。</param>
    /// <param name="serviceKey">目标容器内部的 keyed 服务键，与模块容器名不同；null 表示解析普通服务。</param>
    /// <param name="serviceType">DI 注册的服务类型，可为页面的父类或接口；null 使用 viewType。</param>
    public void Register(string target, Type viewType, string? containerName = null, string? serviceKey = null, Type? serviceType = null) {
        ArgumentNullException.ThrowIfNull(viewType);
        var registeredType = serviceType ?? viewType;
        if (!registeredType.IsAssignableFrom(viewType)) {
            throw new ArgumentException($"页面类型 '{viewType}' 不能赋值给服务类型 '{registeredType}'。", nameof(serviceType));
        }
        RegisterCore(target, provider => {
            var view = serviceKey is null
                ? provider.GetRequiredService(registeredType)
                : provider.GetRequiredKeyedService(registeredType, serviceKey);
            if (!viewType.IsInstanceOfType(view)) {
                throw new InvalidOperationException($"导航目标 '{target}' 通过服务类型 '{registeredType}' 和键 '{serviceKey}' 解析到 '{view.GetType()}'，但需要页面类型 '{viewType}'。");
            }
            return view;
        }, containerName, viewType, serviceKey);
    }

    /// <summary>注册显式工厂；执行时通过 ScaffoldDiCollection 获取指定模块容器。</summary>
    /// <param name="target">唯一导航路由名，不能包含查询参数或片段。</param>
    /// <param name="factory">接收目标容器并返回非 null 页面实例的工厂；上下文随后由生成接口初始化。</param>
    /// <param name="containerName">页面所属子容器的 ContainerName；null 按 ServiceProvider(null) 获取父容器。</param>
    /// <param name="viewType">可选的页面类型提示，用于寻找可复用页面；null 时仅按注册记录身份复用。</param>
    public void Register(string target, Func<IServiceProvider, object> factory, string? containerName = null, Type? viewType = null) {
        RegisterCore(target, factory, containerName, viewType, null);
    }

    public bool MatchesRegistration(string target, string containerName, string? serviceKey) {
        lock (_sync) {
            return _registrations.TryGetValue(target, out var registered) && registered.ContainerName == containerName && registered.ServiceKey == serviceKey;
        }
    }

    private void RegisterCore(string target, Func<IServiceProvider, object> factory, string? containerName, Type? viewType, string? serviceKey, bool vmDriven = false) {
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        ArgumentNullException.ThrowIfNull(factory);
        if (containerName is not null) { ArgumentException.ThrowIfNullOrWhiteSpace(containerName); }
        if (target.IndexOfAny(['?', '#']) >= 0) { throw new ArgumentException("导航注册名不能包含查询参数或片段。", nameof(target)); }
        lock (_sync) {
            if (!_registrations.TryAdd(target, new Registration(factory, containerName, viewType, serviceKey, vmDriven))) {
                throw new InvalidOperationException($"导航目标 '{target}' 已注册。");
            }
        }
    }

    /// <summary>获取已注册目标；未知目标不回退到类型名称反射解析。</summary>
    /// <param name="target">目标 URI；匹配路由时忽略查询字符串与片段。</param>
    /// <returns>包含页面工厂、模块容器名和可选类型提示的注册记录。</returns>
    internal Registration Get(Uri target) {
        var text = target.OriginalString;
        var separator = text.IndexOfAny(['?', '#']);
        var name = separator >= 0 ? text[..separator] : text;
        lock (_sync) {
            return _registrations.TryGetValue(name, out var registration)
                ? registration : throw new KeyNotFoundException($"导航目标 '{name}' 未注册。");
        }
    }

    /// <summary>按容器注册名查找已构建的模块容器；未知名称直接失败，不向父容器回退。</summary>
    /// <param name="containerName">构建子容器时登记的 ContainerName；null 按 ScaffoldDiCollection 的规则获取父容器。</param>
    /// <returns>已存在的目标容器实例，不创建新容器。</returns>
    internal static IServiceProvider ResolveProvider(string? containerName) {
        if (containerName is not null) { ArgumentException.ThrowIfNullOrWhiteSpace(containerName); }
        try {
            return ScaffoldDiCollection.ServiceProvider(containerName)
                ?? throw new InvalidOperationException(containerName is null
                    ? "父容器尚未构建，请先调用 BuildServiceProviderAndOpenChild。"
                    : $"模块容器 '{containerName}' 尚未构建。");
        } catch (KeyNotFoundException error) {
            throw new InvalidOperationException($"模块容器 '{containerName}' 未注册，请使用构建子容器时的 ContainerName。", error);
        }
    }

    internal sealed record Registration(Func<IServiceProvider, object> Factory, string? ContainerName, Type? ViewType, string? ServiceKey = null, bool VmDriven = false) {
        /// <summary>按现有容器规则解析视图，并通过生成的接口初始化 DataContext。</summary>
        /// <returns>已创建且已通过 IScaffoldDataContext 初始化的页面实例。</returns>
        public object Resolve(Action<object>? validate = null) {
            var provider = ResolveProvider(ContainerName);
            var view = Factory(provider) ?? throw new InvalidOperationException("导航工厂返回了 null。");
            if (view is PendingPage pending) {
                validate?.Invoke(pending.View);
                pending.Initialize();
                return pending.View;
            }
            validate?.Invoke(view);
            if (view is IScaffoldDataContext dataContext) { dataContext.SetDataContext(provider); }
            return view;
        }
    }
}
