using Microsoft.Extensions.DependencyInjection;
using System.Xml;
using System.Xml.Linq;

namespace Scaffold.Mvvm.Module;

public record UsingModuleKeys(string[] Keys);

public static class UsingModuleKeysExtensions {
    public static IServiceCollection AddUsingModuleKeys(this IServiceCollection serviceCollection,
        string? modulePath = null) {
        ArgumentNullException.ThrowIfNull(serviceCollection);
        modulePath ??= Path.Combine(AppContext.BaseDirectory, "module.config");
        ArgumentException.ThrowIfNullOrWhiteSpace(modulePath);
        var fullPath = Path.GetFullPath(modulePath);
        UsingModuleKeys moduleKeys;
        try {
            using var stream = File.OpenRead(fullPath);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null
            });
            var root = XDocument.Load(reader, LoadOptions.SetLineInfo).Root;
            if (root is null || root.Name != "ScaffoldModules") {
                throw ConfigurationError(root, "根节点必须为 <ScaffoldModules>。");
            }
            var keys = new List<string>();
            var uniqueKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var group in root.Elements()) {
                if (group.Name != "unitModules") {
                    throw ConfigurationError(group, "<ScaffoldModules> 下只允许 <unitModules Name=\"分组名称\"> 节点。");
                }
                if (string.IsNullOrWhiteSpace((string?)group.Attribute("Name"))) {
                    throw ConfigurationError(group, "<unitModules> 必须提供非空的 Name 属性。");
                }
                foreach (var module in group.Elements()) {
                    if (module.Name != "Module" || module.HasElements) {
                        throw ConfigurationError(module, "<unitModules> 下只允许不含子元素的 <Module Name=\"模块名称\" /> 节点。");
                    }
                    var name = ((string?)module.Attribute("Name"))?.Trim();
                    if (string.IsNullOrEmpty(name)) {
                        throw ConfigurationError(module, "<Module> 必须提供非空的 Name 属性，例如 <Module Name=\"FoundationModule\" />。");
                    }
                    if (uniqueKeys.Add(name)) {
                        keys.Add(name);
                    }
                }
            }
            moduleKeys = new UsingModuleKeys(keys.ToArray());
        } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or XmlException) {
            throw new InvalidOperationException($"加载模块配置 '{fullPath}' 失败：{exception.Message}", exception);
        }
        serviceCollection.AddSingleton(moduleKeys);
        return serviceCollection;
    }

    public static IServiceProvider BuildUsingModules(this IServiceProvider serviceProvider) {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        var projectModule = serviceProvider.GetRequiredService<ProjectModule>();
        var usingModule = serviceProvider.GetRequiredService<UsingModuleKeys>();

        var keys = new HashSet<string>(usingModule.Keys, StringComparer.Ordinal);
        projectModule.SetUsingModules(module => keys.Contains(module.Key));
        
        return serviceProvider;
    }

    private static XmlException ConfigurationError(XElement? element, string message) {
        var lineInfo = (IXmlLineInfo?)element;
        return new XmlException(message, null, lineInfo?.LineNumber ?? 0, lineInfo?.LinePosition ?? 0);
    }
}
