using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Scaffold.DiProvider.Gen;

[Generator(LanguageNames.CSharp)]
public sealed partial class ScaffoldConstructorGenerator : IIncrementalGenerator {
    private const string AttributeName = "Scaffold.DiProvider.Gen.ScaffoldConstructorAttribute";
    private const string DiNamespace = "global::Microsoft.Extensions.DependencyInjection.";

    private static readonly DiagnosticDescriptor InvalidConstructor = new(
        "SDI001", "无法生成构造函数注册", "构造函数 '{0}' 无法注册：{1}",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DuplicateConstructor = new(
        "SDI002", "重复的注入构造函数", "类型 '{0}' 只能有一个标记 ScaffoldConstructor 的构造函数",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var constructors = context.SyntaxProvider.ForAttributeWithMetadataName(
            AttributeName,
            static (node, _) => node is ConstructorDeclarationSyntax,
            static (attributeContext, _) => (IMethodSymbol)attributeContext.TargetSymbol);
        var modules = context.SyntaxProvider.ForAttributeWithMetadataName(
            "Scaffold.DiProvider.Gen.SingletonModuleAttribute",
            static (node, _) => node is TypeDeclarationSyntax,
            static (attributeContext, _) => (INamedTypeSymbol)attributeContext.TargetSymbol);
        context.RegisterSourceOutput(context.CompilationProvider.Combine(constructors.Collect()).Combine(modules.Collect()),
            static (sourceContext, input) => Generate(sourceContext, input.Left.Left, input.Left.Right, input.Right));
    }

    private static void Generate(SourceProductionContext context, Compilation compilation,
        ImmutableArray<IMethodSymbol> constructors, ImmutableArray<INamedTypeSymbol> modules) {
        GenerateModuleSingleton(context, compilation, modules);
        var source = new StringBuilder();
        var assemblyName = compilation.AssemblyName ?? "Assembly";
        var namespaceName = "_" + new string(assemblyName.Select(character =>
            char.IsLetterOrDigit(character) || character == '_' ? character : '_').ToArray());
        source.AppendLine("#nullable enable");
        source.Append("namespace Scaffold.Generated.").Append(namespaceName).AppendLine(" {");
        source.AppendLine("    public static class ScaffoldServiceCollectionExtensions {");
        source.Append("        public static ").Append(DiNamespace).Append("IServiceCollection AddScaffoldServices(this ")
            .Append(DiNamespace).AppendLine("IServiceCollection services) {");
        source.AppendLine("            if (services is null) throw new global::System.ArgumentNullException(nameof(services));");
        var seenTypes = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var constructor in constructors.OrderBy(symbol => symbol.ContainingType.ToDisplayString(), StringComparer.Ordinal)) {
            context.CancellationToken.ThrowIfCancellationRequested();
            var serviceType = constructor.ContainingType;
            if (!seenTypes.Add(serviceType)) {
                continue;
            }
            if (constructors.Count(candidate => SymbolEqualityComparer.Default.Equals(candidate.ContainingType, serviceType)) > 1) {
                context.ReportDiagnostic(Diagnostic.Create(DuplicateConstructor, constructor.Locations.FirstOrDefault(), serviceType.ToDisplayString()));
                continue;
            }
            var reason = ValidateConstructor(compilation, constructor);
            var attribute = constructor.GetAttributes().First(item => item.AttributeClass?.ToDisplayString() == AttributeName);
            var lifetime = 2;
            string? serviceKey = null;
            foreach (var argument in attribute.NamedArguments) {
                if (argument.Key == "ServiceLifetime" && argument.Value.Value is int value) {
                    lifetime = value;
                } else if (argument.Key == "ServiceKeyed") {
                    serviceKey = argument.Value.Value as string;
                }
            }
            if (lifetime < 0 || lifetime > 2) {
                reason = "ServiceLifetime 必须为 Singleton、Scoped 或 Transient";
            }
            if (reason is not null) {
                context.ReportDiagnostic(Diagnostic.Create(InvalidConstructor, constructor.Locations.FirstOrDefault(), constructor.ToDisplayString(), reason));
                continue;
            }
            var typeName = serviceType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var factoryName = "factory" + seenTypes.Count;
            source.Append("            global::System.Func<global::System.IServiceProvider, ").Append(typeName)
                .Append("> ").Append(factoryName).Append(" = static provider => new ").Append(typeName).Append('(');
            source.Append(string.Join(", ", constructor.Parameters.Select(parameter => ResolveParameter(parameter))));
            source.AppendLine(");");
            var methodName = lifetime == 0 ? "Singleton" : lifetime == 1 ? "Scoped" : "Transient";
            source.Append("            ").Append(DiNamespace).Append("ServiceCollectionServiceExtensions.Add")
                .Append(serviceKey is null ? "" : "Keyed").Append(methodName).Append('<').Append(typeName).Append(">(services, ");
            if (serviceKey is not null) {
                source.Append(SymbolDisplay.FormatLiteral(serviceKey, true)).Append(", (provider, key) => ")
                    .Append(factoryName).AppendLine("(provider));");
            } else {
                source.Append(factoryName).AppendLine(");");
            }
        }
        source.AppendLine("            return services;");
        source.AppendLine("        }");
        source.AppendLine("    }");
        source.AppendLine("}");
        context.AddSource("ScaffoldServiceCollectionExtensions.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        var projectName = new string(assemblyName.Where(char.IsLetterOrDigit).ToArray());
        if (projectName.Length == 0) {
            projectName = "Assembly";
        }
        var moduleNames = modules.IsDefaultOrEmpty
            ? new[] { projectName.EndsWith("Module", StringComparison.Ordinal) ? projectName : projectName + "Module" }
            : modules.Select(module => module.Name).Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        var extensions = new StringBuilder();
        extensions.AppendLine("#nullable enable");
        extensions.AppendLine("namespace Microsoft.Extensions.DependencyInjection {");
        extensions.Append("    public static class Generated").Append(projectName).AppendLine("ServiceCollectionExtensions {");
        foreach (var moduleName in moduleNames) {
            extensions.Append("        public static ").Append(DiNamespace).Append("IServiceCollection Add")
                .Append(moduleName).Append("(this ").Append(DiNamespace).AppendLine("IServiceCollection services) {");
            extensions.Append("            return global::Scaffold.Generated.").Append(namespaceName)
                .AppendLine(".ScaffoldServiceCollectionExtensions.AddScaffoldServices(services);");
            extensions.AppendLine("        }");
        }
        extensions.AppendLine("    }");
        extensions.AppendLine("}");
        context.AddSource("ModuleServiceCollectionExtensions.g.cs", SourceText.From(extensions.ToString(), Encoding.UTF8));
    }

    private static string? ValidateConstructor(Compilation compilation, IMethodSymbol constructor) {
        var serviceType = constructor.ContainingType;
        if (serviceType.TypeKind != TypeKind.Class || serviceType.IsAbstract || constructor.IsStatic) {
            return "仅支持非抽象类的实例构造函数";
        }
        for (var containingType = serviceType; containingType is not null; containingType = containingType.ContainingType) {
            if (containingType.Arity > 0 || containingType.IsFileLocal) {
                return "不支持开放泛型、嵌套于泛型中的类型或 file 类型";
            }
        }
        if (!compilation.IsSymbolAccessibleWithin(serviceType, compilation.Assembly) ||
            !compilation.IsSymbolAccessibleWithin(constructor, compilation.Assembly)) {
            return "类型及构造函数必须可从当前程序集访问（public 或 internal）";
        }
        if (constructor.Parameters.Any(parameter => parameter.RefKind != RefKind.None ||
            parameter.Type.IsRefLikeType || parameter.Type.TypeKind == TypeKind.Pointer ||
            parameter.Type.TypeKind == TypeKind.FunctionPointer || parameter.Type.TypeKind == TypeKind.Error)) {
            return "不支持 ref/out/in、ref struct、指针或无法解析的参数类型";
        }
        if (!constructor.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() ==
            "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute")) {
            for (var baseType = serviceType; baseType is not null; baseType = baseType.BaseType) {
                if (baseType.GetMembers().Any(member => member is IPropertySymbol { IsRequired: true } || member is IFieldSymbol { IsRequired: true })) {
                    return "含 required 成员的类型需要在构造函数上标记 SetsRequiredMembers";
                }
            }
        }
        return null;
    }

    private static string ResolveParameter(IParameterSymbol parameter) {
        if (parameter.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString() == "System.IServiceProvider") {
            return "provider";
        }
        var typeName = parameter.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
            .ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        return DiNamespace + "ServiceProviderServiceExtensions.GetRequiredService<" + typeName + ">(provider)";
    }
}
