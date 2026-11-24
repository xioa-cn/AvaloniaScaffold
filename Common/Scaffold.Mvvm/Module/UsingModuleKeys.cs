using Microsoft.Extensions.DependencyInjection;
using System.Xml;
using System.Xml.Linq;

namespace Scaffold.Mvvm.Module;

public sealed record ContainerModule(string ContainerName, string ModuleName);

public record UsingModuleKeys(IReadOnlyList<ContainerModule> Containers) {
    public string ConfigurationPath { get; init; } = Path.Combine(AppContext.BaseDirectory, "module.config");
}

public static class UsingModuleKeysExtensions {
    /// <summary>
    /// 解析module.config 确认要使用哪些模块文件
    /// </summary>
    /// <param name="serviceCollection"></param>
    /// <param name="modulePath"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentNullException"></exception>
    /// <exception cref="ArgumentException"></exception>
    /// <exception cref="XmlException"></exception>
    /// <exception cref="InvalidOperationException"></exception>
    public static IServiceCollection AddUsingModule(this IServiceCollection serviceCollection,
        string? modulePath = null) {
        ArgumentNullException.ThrowIfNull(serviceCollection);
        modulePath ??= Path.Combine(AppContext.BaseDirectory, "module.config");
        ArgumentException.ThrowIfNullOrWhiteSpace(modulePath);
        var fullPath = Path.GetFullPath(modulePath);
        UsingModuleKeys moduleKeys;
        try {
            using var stream = File.OpenRead(fullPath);
            moduleKeys = ParseConfiguration(stream) with { ConfigurationPath = fullPath };
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or XmlException) {
            throw new InvalidOperationException($"加载模块配置 '{fullPath}' 失败：{exception.Message}", exception);
        }
        serviceCollection.AddSingleton(moduleKeys);
        return serviceCollection;
    }

    public static UsingModuleKeys ParseConfiguration(Stream stream) {
            using var reader = XmlReader.Create(stream, new XmlReaderSettings {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            });
            var root = XDocument.Load(reader, LoadOptions.SetLineInfo).Root;
            if (root is null || root.Name != "ScaffoldModules") {
                throw ConfigurationError(root, "根节点必须为 <ScaffoldModules>。");
            }
            var containers = new List<ContainerModule>();
            var uniqueContainerNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var container in root.Elements()) {
                if (container.Name != "Container") {
                    throw ConfigurationError(container, "<ScaffoldModules> 下只允许 <Container Name=\"容器名称\"> 节点。");
                }
                var containerName = ((string?)container.Attribute("Name"))?.Trim();
                if (string.IsNullOrEmpty(containerName)) {
                    throw ConfigurationError(container, "<Container> 必须提供非空的 Name 属性。");
                }
                if (!uniqueContainerNames.Add(containerName)) {
                    throw ConfigurationError(container, $"容器名称 '{containerName}' 重复。");
                }

                var modules = container.Elements().ToArray();
                if (modules.Length != 1 || modules[0].Name != "Module" || modules[0].HasElements) {
                    throw ConfigurationError(container, "每个 <Container> 必须且只能包含一个不带子元素的 <Module Name=\"模块名称\" /> 节点。");
                }

                var moduleName = ((string?)modules[0].Attribute("Name"))?.Trim();
                if (string.IsNullOrEmpty(moduleName)) {
                    throw ConfigurationError(modules[0], "<Module> 必须提供非空的 Name 属性。");
                }

                containers.Add(new ContainerModule(containerName, moduleName));
            }
            return new UsingModuleKeys(containers.AsReadOnly());
    }

    /// <summary>
    /// 确认要使用的模块有哪些 通过module.config进行识别
    /// </summary>
    /// <param name="serviceProvider"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentNullException"></exception>
    public static IServiceProvider BuildUsingModules(this IServiceProvider serviceProvider) {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        var projectModule = serviceProvider.GetRequiredService<ProjectModule>();
        var usingModule = serviceProvider.GetRequiredService<UsingModuleKeys>();

        var moduleNames = new HashSet<string>(usingModule.Containers.Select(container => container.ModuleName), StringComparer.Ordinal);
        projectModule.SetUsingModules(module => moduleNames.Contains(module.Key));
        
        return serviceProvider;
    }

    private static XmlException ConfigurationError(XElement? element, string message) {
        var lineInfo = (IXmlLineInfo?)element;
        return new XmlException(message, null, lineInfo?.LineNumber ?? 0, lineInfo?.LinePosition ?? 0);
    }
}
