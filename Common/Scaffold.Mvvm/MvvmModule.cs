using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scaffold.Common.Package.Startup;
using Scaffold.Configuration.Settings;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.DependencyInjection.Shared;
using Scaffold.Mvvm.Desktops;
using Scaffold.Mvvm.Navigation.Services;
using Scaffold.Mvvm.Navigation;
using Scaffold.Mvvm.Region;
using Scaffold.Mvvm.Region.Services;

namespace Scaffold.Mvvm;

[SingletonModule]
[ModuleName("Mvvm")]
public partial class MvvmModule : Module.ScaffoldModule {
    public override void StartupCommand(StartupCommand? command = null) {
    }

    /// <summary>注册模块私有服务；区域和导航服务已由静态构造登记为共享服务。</summary>
    public override void RegisterTypes(IServiceCollection servicesCollection) {
    }

    public override void OnInitialized(IServiceProvider containerProvider) {
    }

    public override void OnShutdown() {
    }

    /// <summary>在 AddSharedService 封存注册表之前登记共享单例，所有实例由父容器工厂创建。</summary>
    static MvvmModule() {
        SharedServiceCollection.Instance
            .Register<INotificationMessage>(_ => new NotificationMessage())
            .Register<IDesktopToplevel>(sp => {
                var desktopToplevel = new DesktopToplevel();
                return desktopToplevel;
            })
            .Register<NavigationRegistry>(_ => new NavigationRegistry())
            .Register<INavigationService>(provider => provider.GetRequiredService<NavigationRegistry>())
            .Register<RegionManager>(provider => new RegionManager(provider.GetRequiredService<NavigationRegistry>()))
            .Register<IRegionManager>(provider => provider.GetRequiredService<RegionManager>());
    }
}