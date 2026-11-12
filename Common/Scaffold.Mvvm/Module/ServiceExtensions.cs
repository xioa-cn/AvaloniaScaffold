using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Mvvm.Module;

public static class ServiceExtensions {
    /// <summary>
    /// 导入本地模块管理类
    /// </summary>
    /// <param name="serviceCollection"></param>
    /// <param name="action"></param>
    /// <returns></returns>
    public static IServiceCollection AddProjectModule(this IServiceCollection serviceCollection,Action<ProjectModule>? action = null) {
        var projectModule = new ProjectModule();
        action?.Invoke(projectModule);
        serviceCollection.AddSingleton<ProjectModule>(sp => projectModule);
        
        return serviceCollection;
    }
}