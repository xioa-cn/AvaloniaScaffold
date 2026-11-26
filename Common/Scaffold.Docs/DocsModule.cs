using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Package.Startup;
using Scaffold.DependencyInjection.Attributes;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Module;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs;

[DependencyGraph(RelativePath = "./DependencyGraph.md")]
[LanguageDetection(Source = "Locales", Instance = true, Generator = "DocsModuleLang")]
[SingletonModule]
[ModuleName("Scaffold.Docs", GeneratorClassName = "DocsModuleCfg")]
public partial class DocsModule : ScaffoldModule {
    public override void StartupCommand(StartupCommand? command = null) { }

    public override void RegisterTypes(IServiceCollection servicesCollection) {
        servicesCollection.AddDocsModule();
    }

    [RouterGen(typeof(INavigationService), "ScaffoldDocs")]
    [RouteRegister(RegisterType = typeof(INavigationService), RegisterMethod = "RegisterDocsModuleRoutes")]
    public override void OnInitialized(IServiceProvider containerProvider) {
        _ = DocsModuleLang.Instance;
        containerProvider.GetRequiredService<INavigationService>().RegisterDocsModuleRoutes();
    }

    public override void OnShutdown() { }
}
