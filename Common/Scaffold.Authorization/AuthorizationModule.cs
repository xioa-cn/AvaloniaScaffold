using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Package.Startup;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Mvvm.Module;

namespace Scaffold.Authorization;

[SingletonModule]
[ModuleName("Authorization")]
public partial class AuthorizationModule : ScaffoldModule {
    public override void StartupCommand(StartupCommand? command = null) {
    }

    public override void RegisterTypes(IServiceCollection servicesCollection) {
    }

    public override void OnInitialized(IServiceProvider containerProvider) {
    }

    public override void OnShutdown() {
    }

}