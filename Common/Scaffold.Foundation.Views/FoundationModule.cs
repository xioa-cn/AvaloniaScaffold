using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Package.Startup;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Module;

namespace Scaffold.Foundation.Views;

[SingletonModule]
public partial class FoundationModule : ScaffoldModule {
    public override void StartupCommand(StartupCommand? command = null) {
    }

    public override void RegisterTypes(IServiceCollection servicesCollection) {
        servicesCollection.AddFoundationModule();
    }

    public override void OnInitialized(IServiceProvider containerProvider) {
    }

    public override void OnShutdown() {
    }
}
