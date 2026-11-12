using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Package.Startup;

namespace Scaffold.Mvvm.Module;

public abstract class ScaffoldModule {
    
    protected ScaffoldModule() { }
    public abstract void StartupCommand(StartupCommand? command = null);
    public abstract void RegisterTypes(IServiceCollection servicesCollection);
    public abstract void OnInitialized(IServiceProvider containerProvider);
    public abstract void OnShutdown();
}