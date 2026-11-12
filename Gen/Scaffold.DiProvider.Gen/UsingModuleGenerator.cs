using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Scaffold.DiProvider.Gen;

[Generator(LanguageNames.CSharp)]
public sealed class UsingModuleGenerator : IIncrementalGenerator {
    private const string AutoModuleAttributeName = "Scaffold.DiProvider.Attributes.UsingAutoModuleAttribute";
    private const string ModuleNameAttributeName = "Scaffold.DiProvider.Attributes.ModuleNameAttribute";
    private const string SingletonAttributeName = "Scaffold.DiProvider.Gen.SingletonModuleAttribute";
    private const string ModuleBaseName = "Scaffold.Mvvm.Module.ScaffoldModule";

    private static readonly DiagnosticDescriptor MultipleAutoModules = new(
        "SDI007", "一个项目只能声明一个自动模块入口",
        "项目 '{0}' 中存在多个 [UsingAutoModule] 类：{1}",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor InvalidAutoModule = new(
        "SDI008", "无法自动注册模块", "模块 '{0}' 无法自动注册：{1}",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DuplicateModuleName = new(
        "SDI009", "模块名称重复", "ModuleName '{0}' 对应多个模块：{1}",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor CollectionConflict = new(
        "SDI010", "自动模块注册类名称冲突", "命名空间 '{0}' 已包含 ModuleCollection 类型，请移除手写注册类或重命名该类型",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var entryTypes = context.SyntaxProvider.ForAttributeWithMetadataName(
            AutoModuleAttributeName,
            static (node, _) => node is ClassDeclarationSyntax or RecordDeclarationSyntax,
            static (attributeContext, _) => (INamedTypeSymbol)attributeContext.TargetSymbol);
        context.RegisterSourceOutput(context.CompilationProvider.Combine(entryTypes.Collect()),
            static (sourceContext, input) => Generate(sourceContext, input.Left, input.Right));
    }

    private static void Generate(SourceProductionContext context, Compilation compilation,
        ImmutableArray<INamedTypeSymbol> candidates) {
        var entries = candidates.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
            .OrderBy(entry => entry.ToDisplayString(), StringComparer.Ordinal).ToArray();
        if (entries.Length == 0) {
            return;
        }
        if (entries.Length > 1) {
            var names = string.Join("、", entries.Select(entry => entry.ToDisplayString()));
            foreach (var entry in entries) {
                context.ReportDiagnostic(Diagnostic.Create(MultipleAutoModules, entry.Locations.FirstOrDefault(), compilation.AssemblyName, names));
            }
            return;
        }

        var entryType = entries[0];
        var entryNamespace = entryType.ContainingNamespace;
        if (entryNamespace.GetTypeMembers("ModuleCollection").Any()) {
            context.ReportDiagnostic(Diagnostic.Create(CollectionConflict, entryType.Locations.FirstOrDefault(), entryNamespace.ToDisplayString()));
            return;
        }

        var moduleBase = compilation.GetTypeByMetadataName(ModuleBaseName);
        if (moduleBase is null) {
            context.ReportDiagnostic(Diagnostic.Create(InvalidAutoModule, entryType.Locations.FirstOrDefault(), entryType.ToDisplayString(),
                $"找不到 {ModuleBaseName}，请引用 Scaffold.Mvvm"));
            return;
        }

        var modules = new List<(string Name, INamedTypeSymbol Type)>();
        var assemblies = compilation.SourceModule.ReferencedAssemblySymbols.Concat(new[] { compilation.Assembly })
            .Distinct<IAssemblySymbol>(SymbolEqualityComparer.Default);
        var invalid = false;
        foreach (var assembly in assemblies) {
            foreach (var type in EnumerateTypes(assembly.GlobalNamespace)) {
                context.CancellationToken.ThrowIfCancellationRequested();
                var nameAttribute = type.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == ModuleNameAttributeName);
                var hasSingleton = type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == SingletonAttributeName);
                var inheritsModule = InheritsModule(type, moduleBase);
                if (nameAttribute is null && !(hasSingleton && inheritsModule)) {
                    continue;
                }

                var name = nameAttribute?.ConstructorArguments.FirstOrDefault().Value as string;
                if (nameAttribute is not null) {
                    foreach (var argument in nameAttribute.NamedArguments) {
                        if (argument.Key == "ModuleName") {
                            name = argument.Value.Value as string;
                        }
                    }
                }

                string? reason = null;
                if (string.IsNullOrWhiteSpace(name)) {
                    reason = "必须在模块类上使用 [ModuleName(\"模块名称\")] 并提供非空名称";
                } else if (!hasSingleton) {
                    reason = "必须使用 [SingletonModule] 生成 Instance 单例";
                } else if (!inheritsModule || type.IsAbstract || type.IsStatic) {
                    reason = "必须是继承 ScaffoldModule 的非抽象、非静态类";
                } else if (!compilation.IsSymbolAccessibleWithin(type, compilation.Assembly) || HasUnsupportedContainer(type)) {
                    reason = "模块及其外层类型必须非泛型、非 file，并可从启动项目访问";
                } else if (!SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly) &&
                    !type.GetMembers("Instance").OfType<IPropertySymbol>().Any(property => property.IsStatic &&
                        SymbolEqualityComparer.Default.Equals(property.Type, type) && property.GetMethod is not null &&
                        compilation.IsSymbolAccessibleWithin(property.GetMethod, compilation.Assembly))) {
                    reason = "引用模块缺少可访问的静态 Instance 属性，请在模块项目中启用单例生成器";
                }

                if (reason is not null) {
                    context.ReportDiagnostic(Diagnostic.Create(InvalidAutoModule,
                        type.Locations.FirstOrDefault(location => location.IsInSource) ?? entryType.Locations.FirstOrDefault(),
                        type.ToDisplayString(), reason));
                    invalid = true;
                    continue;
                }
                modules.Add((name!, type));
            }
        }

        foreach (var duplicate in modules.GroupBy(module => module.Name, StringComparer.Ordinal).Where(group => group.Count() > 1)) {
            context.ReportDiagnostic(Diagnostic.Create(DuplicateModuleName, entryType.Locations.FirstOrDefault(), duplicate.Key,
                string.Join("、", duplicate.Select(module => module.Type.ToDisplayString()).OrderBy(name => name, StringComparer.Ordinal))));
            invalid = true;
        }
        if (invalid) {
            return;
        }

        var source = new StringBuilder("#nullable enable\n");
        var indent = "";
        if (!entryNamespace.IsGlobalNamespace) {
            source.Append("namespace ").Append(entryNamespace.ToDisplayString()).AppendLine(" {");
            indent = "    ";
        }
        source.Append(indent).AppendLine("public static class ModuleCollection {");
        source.Append(indent).AppendLine("    public static global::System.IServiceProvider BuildLocatorModules(this global::System.IServiceProvider serviceProvider) {");
        source.Append(indent).AppendLine("        if (serviceProvider is null) throw new global::System.ArgumentNullException(nameof(serviceProvider));");
        source.Append(indent).AppendLine("        var projectModule = global::Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<global::Scaffold.Mvvm.Module.ProjectModule>(serviceProvider);");
        source.Append(indent).AppendLine("        projectModule.LocatorModule(new global::System.Collections.Generic.Dictionary<string, global::Scaffold.Mvvm.Module.ScaffoldModule>(global::System.StringComparer.Ordinal) {");
        foreach (var module in modules.OrderBy(module => module.Name, StringComparer.Ordinal)) {
            source.Append(indent).Append("            [").Append(SymbolDisplay.FormatLiteral(module.Name, true)).Append("] = ")
                .Append(module.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).AppendLine(".Instance,");
        }
        source.Append(indent).AppendLine("        });");
        source.Append(indent).AppendLine("        return serviceProvider;");
        source.Append(indent).AppendLine("    }");
        source.Append(indent).AppendLine("}");
        if (!entryNamespace.IsGlobalNamespace) {
            source.AppendLine("}");
        }
        context.AddSource("ModuleCollection.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
    }

    private static IEnumerable<INamedTypeSymbol> EnumerateTypes(INamespaceOrTypeSymbol container) {
        foreach (var member in container.GetMembers()) {
            if (member is INamespaceSymbol namespaceSymbol) {
                foreach (var type in EnumerateTypes(namespaceSymbol)) {
                    yield return type;
                }
            } else if (member is INamedTypeSymbol typeSymbol) {
                yield return typeSymbol;
                foreach (var nestedType in EnumerateTypes(typeSymbol)) {
                    yield return nestedType;
                }
            }
        }
    }

    private static bool InheritsModule(INamedTypeSymbol type, INamedTypeSymbol moduleBase) {
        for (var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType) {
            if (SymbolEqualityComparer.Default.Equals(baseType, moduleBase)) {
                return true;
            }
        }
        return false;
    }

    private static bool HasUnsupportedContainer(INamedTypeSymbol type) {
        for (var current = type; current is not null; current = current.ContainingType) {
            if (current.Arity > 0 || current.IsFileLocal) {
                return true;
            }
        }
        return false;
    }
}