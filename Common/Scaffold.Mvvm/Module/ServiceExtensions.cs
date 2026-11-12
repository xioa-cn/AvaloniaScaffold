using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Mvvm.Module;

public static class ServiceExtensions {
    /// <summary>
    /// 导入本地模块管理类
    /// </summary>
    /// <param name="serviceCollection"></param>
    /// <returns></returns>
    public static IServiceCollection AddProjectModule(this IServiceCollection serviceCollection) {
        serviceCollection.AddSingleton<ProjectModule>(sp => new ProjectModule());
        
        return serviceCollection;
    }
}