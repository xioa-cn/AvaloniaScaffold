using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Package.Startup;
using Scaffold.DependencyInjection.Extensions;

namespace Scaffold.Mvvm.Module;

public static class InitializedModule {
    public static IServiceProvider UseModule(this IServiceProvider serviceProvider) {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        if (!ReferenceEquals(ScaffoldDiCollection.ServiceProvider(), serviceProvider)) {
            throw new InvalidOperationException("请先使用 BuildServiceProviderAndOpenChild 构建主容器，再调用 UseModule。");
        }

        var projectModule = serviceProvider.GetRequiredService<ProjectModule>();
        var usingModules = projectModule.UsingModules ??
            throw new InvalidOperationException("请先调用 AddProjectModule(ModuleCollection.AddLocatorModules) 注册模块，并在构建主容器后调用 BuildUsingModules，再调用 UseModule。");
        var moduleKeys = serviceProvider.GetRequiredService<UsingModuleKeys>();
        var modules = new List<(string ContainerName, ScaffoldModule Module, ServiceCollection Services)>();
        var containerNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var container in moduleKeys.Containers) {
            ArgumentException.ThrowIfNullOrWhiteSpace(container.ContainerName);
            ArgumentException.ThrowIfNullOrWhiteSpace(container.ModuleName);
            if (!containerNames.Add(container.ContainerName)) {
                throw new InvalidOperationException($"容器名称 '{container.ContainerName}' 重复。");
            }
            if (!usingModules.TryGetValue(container.ModuleName, out var module)) {
                throw new InvalidOperationException($"容器 '{container.ContainerName}' 对应的模块 '{container.ModuleName}' 未找到或未启用。");
            }
            modules.Add((container.ContainerName, module, new ServiceCollection()));
        }

        var startupCommand = serviceProvider.GetService<StartupCommand>();
        foreach (var module in modules) {
            module.Module.StartupCommand(startupCommand);
        }
        foreach (var module in modules) {
            module.Module.RegisterTypes(module.Services);
        }

        var providers = new List<(ScaffoldModule Module, IServiceProvider Provider)>();
        foreach (var module in modules) {
            providers.Add((module.Module, module.Services.BuildChildServiceProvider(module.ContainerName)));
        }
        foreach (var module in providers) {
            module.Module.OnInitialized(module.Provider);
        }

        return serviceProvider;
    }
}