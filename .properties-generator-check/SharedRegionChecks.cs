using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Shared;
using Scaffold.Mvvm;
using Scaffold.Mvvm.Navigation.Services;
using Scaffold.Mvvm.Navigation;
using Scaffold.Mvvm.Region;
using Scaffold.Mvvm.Region.Services;

internal static class SharedRegionChecks {
    private static ServiceDescriptor[] _registrations = [];

    /// <summary>复用已封存的测试注册描述，为每个隔离测试创建完整父容器。</summary>
    public static ServiceCollection CreateParentServices() {
        IServiceCollection services = new ServiceCollection();
        foreach (var registration in _registrations) { services.Add(registration); }
        return (ServiceCollection)services;
    }

    /// <summary>验证模块静态注册通过共享服务入口创建父子容器共享的同一实例。</summary>
    public static void Run() {
        var module = MvvmModule.Instance;
        var registrations = SharedServiceCollection.Instance.RegisterInfos();
        foreach (var type in new[] { typeof(NavigationRegistry), typeof(INavigationService), typeof(RegionManager), typeof(IRegionManager) }) {
            if (registrations.Count(item => item.ServiceType == type) != 1) {
                throw new Exception("Shared region registration missing or duplicated: " + type.Name);
            }
        }
        var parentServices = new ServiceCollection();
        parentServices.AddSharedService();
        _registrations = parentServices.ToArray();
        using var parent = parentServices.BuildServiceProvider();
        var childServices = new ServiceCollection();
        module.RegisterTypes(childServices);
        if (childServices.Any(item => item.ServiceType == typeof(IRegionManager) || item.ServiceType == typeof(RegionManager) ||
                                      item.ServiceType == typeof(NavigationRegistry) || item.ServiceType == typeof(INavigationService))) {
            throw new Exception("Module registered private copies of shared region services");
        }
        SharedServiceCollection.Instance.AddToChild(childServices, parent);
        using var child = childServices.BuildServiceProvider();
        if (!ReferenceEquals(parent.GetRequiredService<NavigationRegistry>(), child.GetRequiredService<NavigationRegistry>()) ||
            !ReferenceEquals(parent.GetRequiredService<INavigationService>(), child.GetRequiredService<INavigationService>()) ||
            !ReferenceEquals(parent.GetRequiredService<NavigationRegistry>(), parent.GetRequiredService<INavigationService>()) ||
            !ReferenceEquals(parent.GetRequiredService<RegionManager>(), child.GetRequiredService<RegionManager>()) ||
            !ReferenceEquals(parent.GetRequiredService<IRegionManager>(), child.GetRequiredService<IRegionManager>()) ||
            !ReferenceEquals(parent.GetRequiredService<RegionManager>(), parent.GetRequiredService<IRegionManager>())) {
            throw new Exception("Region services were not shared across containers");
        }
        Console.WriteLine("PASS StaticModuleSharedRegionServices");
    }
}
