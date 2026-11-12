using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Package.Startup;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;

namespace Scaffold.Mvvm;

[SingletonModule]
[ModuleName("Mvvm")]
public partial class MvvmModule : Module.ScaffoldModule {
    public override void StartupCommand(StartupCommand? command = null) {
        
    }

    public override void RegisterTypes(IServiceCollection servicesCollection) {
       
    }

    public override void OnInitialized(IServiceProvider containerProvider) {
       
    }

    public override void OnShutdown() {
        
    }

    static MvvmModule() {
        
    }
}