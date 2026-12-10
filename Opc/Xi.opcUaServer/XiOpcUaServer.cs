using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Package.Startup;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Module;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;
using Xi.Opc.Plugins.Base;
// using Xi.Opc.Plugins.Inovance;

namespace Scaffold.Modules.XiOpcUaServer;

[DependencyGraph(RelativePath = "./DependencyGraph.md")]
[LanguageDetection(Source = "Locales", Instance = true, Generator = "XiOpcUaServerLang")]
[SingletonModule]
[ModuleName("XiOpcUaServer", GeneratorClassName = "XiOpcUaServerCfg")]
public partial class XiOpcUaServer : global::Scaffold.Mvvm.Module.ScaffoldModule {
    public override void StartupCommand(StartupCommand? command = null) { }

    public override void RegisterTypes(IServiceCollection servicesCollection) {
        servicesCollection.AddXiOpcUaServer();
        // servicesCollection.AddSingleton<IDeviceDriver, Inovance>();
    }

    [RouterGen(typeof(INavigationService), XiOpcUaServerCfg.Module)]
    [RouteRegister(RegisterType = typeof(INavigationService), RegisterMethod = "RegisterXiOpcUaServerRoutes")]
    public override void OnInitialized(IServiceProvider containerProvider) {
        _ = XiOpcUaServerLang.Instance;
        containerProvider.GetRequiredService<INavigationService>().RegisterXiOpcUaServerRoutes();
    }

    public override void OnShutdown() { }
}
