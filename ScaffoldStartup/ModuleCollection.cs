using Microsoft.Extensions.DependencyInjection;
using Scaffold.Foundation.Views;
using Scaffold.Mvvm.Module;

namespace ScaffoldStartup;

public static class ModuleCollection {
    public static IServiceProvider BuildLocatorModules(this IServiceProvider serviceProvider) {
        var projectModule = serviceProvider.GetRequiredService<ProjectModule>();
        projectModule.LocatorModule(
            new Dictionary<string, ScaffoldModule>() {
                ["Common"] = FoundationModule.Instance
            });

        return serviceProvider;
    }
}