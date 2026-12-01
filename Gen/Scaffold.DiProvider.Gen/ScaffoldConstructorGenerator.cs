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
    private const string ComponentAttributeName = "Scaffold.DiProvider.Attributes.ComponentAttribute";
    private const string ServiceAttributeName = "Scaffold.DiProvider.Attributes.ServiceAttribute";
    private const string DiNamespace = "global::Microsoft.Extensions.DependencyInjection.";

    private static readonly DiagnosticDescriptor InvalidConstructor = new(
        "SDI001", "无法生成构造函数注册", "构造函数 '{0}' 无法注册：{1}",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DuplicateConstructor = new(
        "SDI002", "重复的注入构造函数", "类型 '{0}' 只能有一个标记 ScaffoldConstructor 的构造函数",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor DuplicateServiceMethod = new(
        "SDI006", "重复的服务注册方法名", "类型 '{0}' 与其他类型生成了相同的注册方法名 'Add{1}'",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor MissingComponent = new(
        "SDI029", "注入构造函数的类型标记不正确", "类型 '{0}' 的构造函数使用了 [ScaffoldConstructor]，该类型只能使用 [{1}] 作为注册标记",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor MissingComponentConstructor = new(
        "SDI030", "缺少注入构造函数", "类型 '{0}' 使用了 [{1}]，必须在该类型的一个构造函数上标记 [ScaffoldConstructor]",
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
        var components = context.SyntaxProvider.ForAttributeWithMetadataName(
            ComponentAttributeName,
            static (node, _) => node is TypeDeclarationSyntax,
            static (attributeContext, _) => (INamedTypeSymbol)attributeContext.TargetSymbol);
        var services = context.SyntaxProvider.ForAttributeWithMetadataName(
            ServiceAttributeName,
            static (node, _) => node is TypeDeclarationSyntax,
            static (attributeContext, _) => (INamedTypeSymbol)attributeContext.TargetSymbol);
        context.RegisterSourceOutput(context.CompilationProvider.Combine(constructors.Collect()).Combine(modules.Collect())
                .Combine(components.Collect().Combine(services.Collect())),
            static (sourceContext, input) => Generate(sourceContext, input.Left.Left.Left, input.Left.Left.Right,
                input.Left.Right, input.Right.Left.AddRange(input.Right.Right)));
    }

    private static void Generate(SourceProductionContext context, Compilation compilation,
        ImmutableArray<IMethodSymbol> constructors, ImmutableArray<INamedTypeSymbol> modules,
        ImmutableArray<INamedTypeSymbol> components) {
        GenerateModuleSingleton(context, compilation, modules);
        foreach (var component in components.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)) {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (!constructors.Any(constructor => SymbolEqualityComparer.Default.Equals(constructor.ContainingType, component))) {
                var attribute = component.GetAttributes().First(item => item.AttributeClass?.ToDisplayString() is ComponentAttributeName or ServiceAttributeName);
                context.ReportDiagnostic(Diagnostic.Create(MissingComponentConstructor,
                    attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? component.Locations.FirstOrDefault(),
                    component.ToDisplayString(), attribute.AttributeClass!.ToDisplayString() == ComponentAttributeName ? "Component" : "Service"));
            }
        }
        var projectName = ProjectName(compilation);

        var validConstructors = new List<(IMethodSymbol Constructor, string MethodName, int Lifetime, string? ServiceKey, ITypeSymbol RegistrationType)>();
        var seenTypes = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var control = compilation.GetTypeByMetadataName("Avalonia.Controls.Control");
        foreach (var constructor in constructors.OrderBy(symbol => symbol.ContainingType.ToDisplayString(), StringComparer.Ordinal)) {
            context.CancellationToken.ThrowIfCancellationRequested();
            var serviceType = constructor.ContainingType;
            if (!seenTypes.Add(serviceType)) {
                continue;
            }
            var isView = IsControl(serviceType, control);
            var markers = serviceType.GetAttributes().Where(item => item.AttributeClass?.ToDisplayString() is ComponentAttributeName or ServiceAttributeName).ToArray();
            if (markers.Length != 1 || markers[0].AttributeClass?.ToDisplayString() != (isView ? ComponentAttributeName : ServiceAttributeName)) {
                context.ReportDiagnostic(Diagnostic.Create(MissingComponent, constructor.Locations.FirstOrDefault(), serviceType.ToDisplayString(), isView ? "Component" : "Service"));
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
            var registrationType = (ITypeSymbol)serviceType;
            foreach (var argument in attribute.NamedArguments) {
                if (argument.Key == "ServiceLifetime" && argument.Value.Value is int value) {
                    lifetime = value;
                } else if (argument.Key == "ServiceKeyed") {
                    serviceKey = argument.Value.Value as string;
                } else if (argument.Key == "ServiceType" && argument.Value.Value is ITypeSymbol valueType) {
                    registrationType = valueType;
                }
            }
            if (lifetime < 0 || lifetime > 2) {
                reason = "ServiceLifetime 必须为 Singleton、Scoped 或 Transient";
            }
            reason ??= ValidateRegistrationType(compilation, serviceType, registrationType);
            if (reason is not null) {
                context.ReportDiagnostic(Diagnostic.Create(InvalidConstructor, constructor.Locations.FirstOrDefault(), constructor.ToDisplayString(), reason));
                continue;
            }
            validConstructors.Add((constructor, "Add" + serviceType.Name, lifetime, serviceKey, registrationType));
        }

        var sharedNames = new HashSet<string>(validConstructors.GroupBy(item => item.MethodName, StringComparer.Ordinal)
            .Where(group => group.Count() > 1).Select(group => group.Key), StringComparer.Ordinal);
        for (var index = 0; index < validConstructors.Count; index++) {
            var item = validConstructors[index];
            var type = item.Constructor.ContainingType;
            if (sharedNames.Contains(item.MethodName) && type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == ResponsibilityChainGenerator.ManagerAttribute)) {
                item.MethodName = "Add" + ResponsibilityChainGenerator.ManagerId(type);
                validConstructors[index] = item;
            }
        }
        foreach (var duplicate in validConstructors.GroupBy(item => item.MethodName, StringComparer.Ordinal).Where(group => group.Count() > 1)) {
            foreach (var item in duplicate) {
                context.ReportDiagnostic(Diagnostic.Create(DuplicateServiceMethod,
                    item.Constructor.Locations.FirstOrDefault(), item.Constructor.ContainingType.ToDisplayString(), item.Constructor.ContainingType.Name));
            }
        }

        var duplicateNames = new HashSet<string>(validConstructors.GroupBy(item => item.MethodName, StringComparer.Ordinal)
            .Where(group => group.Count() > 1).Select(group => group.Key), StringComparer.Ordinal);
        validConstructors = validConstructors.Where(item => !duplicateNames.Contains(item.MethodName)).ToList();

        var moduleNames = modules.IsDefaultOrEmpty
            ? new[] { projectName.EndsWith("Module", StringComparison.Ordinal) ? projectName : projectName + "Module" }
            : modules.Select(module => module.Name).Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal).ToArray();

        var extensions = new StringBuilder("#nullable enable\nnamespace Microsoft.Extensions.DependencyInjection {\n");
        extensions.Append("    public static partial class Generated").Append(projectName).AppendLine("ServiceCollectionExtensions {");
        foreach (var (constructor, methodName, lifetime, serviceKey, registrationType) in validConstructors) {
            var implementationTypeName = constructor.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var registrationTypeName = registrationType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var factoryName = "factory";
            extensions.Append("        public static ").Append(DiNamespace).Append("IServiceCollection ").Append(methodName)
                .Append("(this ").Append(DiNamespace).AppendLine("IServiceCollection services) {");
            extensions.AppendLine("            if (services is null) throw new global::System.ArgumentNullException(nameof(services));");
            if (constructor.ContainingType.GetAttributes().Any(item => item.AttributeClass?.ToDisplayString() == ResponsibilityChainGenerator.ManagerAttribute)) {
                extensions.Append("            Register").Append(ResponsibilityChainGenerator.ManagerId(constructor.ContainingType)).AppendLine("ChainHead(services);");
            }
            extensions.Append("            global::System.Func<global::System.IServiceProvider, ").Append(implementationTypeName)
                .Append("> ").Append(factoryName).Append(" = static provider => new ").Append(implementationTypeName).Append('(');
            extensions.Append(string.Join(", ", constructor.Parameters.Select(parameter => ResolveParameter(parameter, serviceKey))));
            extensions.AppendLine(");");
            var lifetimeName = lifetime == 0 ? "Singleton" : lifetime == 1 ? "Scoped" : "Transient";
            extensions.Append("            ").Append(DiNamespace).Append("ServiceCollectionServiceExtensions.Add")
                .Append(serviceKey is null ? "" : "Keyed").Append(lifetimeName).Append('<').Append(registrationTypeName)
                .Append(", ").Append(implementationTypeName).Append(">(services, ");
            if (serviceKey is not null) {
                extensions.Append(SymbolDisplay.FormatLiteral(serviceKey, true)).Append(", (provider, key) => ")
                    .Append(factoryName).AppendLine("(provider));");
            } else {
                extensions.Append(factoryName).AppendLine(");");
            }
            extensions.AppendLine("            return services;");
            extensions.AppendLine("        }");
        }

        foreach (var moduleName in moduleNames) {
            extensions.Append("        public static ").Append(DiNamespace).Append("IServiceCollection Add")
                .Append(moduleName).Append("(this ").Append(DiNamespace).AppendLine("IServiceCollection services) {");
            extensions.AppendLine("            if (services is null) throw new global::System.ArgumentNullException(nameof(services));");
            foreach (var (_, methodName, _, _, _) in validConstructors) {
                extensions.Append("            Generated").Append(projectName).Append("ServiceCollectionExtensions.")
                    .Append(methodName).AppendLine("(services);");
            }
            extensions.AppendLine("            return services;");
            extensions.AppendLine("        }");
        }
        extensions.AppendLine("    }");
        extensions.AppendLine("}");
        context.AddSource("ModuleServiceCollectionExtensions.g.cs", SourceText.From(extensions.ToString(), Encoding.UTF8));
    }

    internal static string ProjectName(Compilation compilation) {
        var name = new string((compilation.AssemblyName ?? "").Where(char.IsLetterOrDigit).ToArray());
        return name.Length == 0 ? "Assembly" : name;
    }

    internal static string? ValidateConstructor(Compilation compilation, IMethodSymbol constructor) {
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

    private static string? ValidateRegistrationType(Compilation compilation, INamedTypeSymbol implementationType, ITypeSymbol registrationType) {
        if (registrationType.TypeKind is not (TypeKind.Class or TypeKind.Interface) ||
            registrationType is INamedTypeSymbol { IsUnboundGenericType: true } || registrationType.IsRefLikeType) {
            return "ServiceType 必须是已构造的类或接口类型";
        }
        if (!compilation.IsSymbolAccessibleWithin(registrationType, compilation.Assembly)) {
            return "ServiceType 必须可从当前程序集访问（public 或 internal）";
        }
        if (!compilation.ClassifyConversion(implementationType, registrationType).IsImplicit) {
            return $"实现类型 '{implementationType.ToDisplayString()}' 不能赋值给 ServiceType '{registrationType.ToDisplayString()}'";
        }
        return null;
    }

    private static bool IsControl(INamedTypeSymbol type, INamedTypeSymbol? control) {
        for (INamedTypeSymbol? current = type; current != null; current = current.BaseType) {
            if (SymbolEqualityComparer.Default.Equals(current, control)) return true;
        }
        return false;
    }

    internal static string ResolveParameter(IParameterSymbol parameter, string? serviceKey) {
        var typeName = parameter.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
            .ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var keyedAttribute = parameter.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() ==
            "Microsoft.Extensions.DependencyInjection.FromKeyedServicesAttribute");
        if (keyedAttribute is not null) {
            var keyExpression = keyedAttribute.ConstructorArguments.Length == 0
                ? serviceKey is null ? "null" : SymbolDisplay.FormatLiteral(serviceKey, true)
                : FormatServiceKey(keyedAttribute.ConstructorArguments[0]);
            return DiNamespace + "ServiceProviderKeyedServiceExtensions.GetRequiredKeyedService<" + typeName + ">(provider, " + keyExpression + ")";
        }
        if (parameter.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated).ToDisplayString() == "System.IServiceProvider") {
            return "provider";
        }
        return DiNamespace + "ServiceProviderServiceExtensions.GetRequiredService<" + typeName + ">(provider)";
    }

    private static string FormatServiceKey(TypedConstant key) {
        if (key.IsNull) {
            return "null";
        }
        if (key.Kind == TypedConstantKind.Type && key.Value is ITypeSymbol type) {
            return "typeof(" + type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ")";
        }
        if (key.Kind == TypedConstantKind.Enum && key.Type is INamedTypeSymbol enumType) {
            return "(" + enumType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ")" +
                SymbolDisplay.FormatPrimitive(key.Value!, true, false);
        }
        if (key.Kind == TypedConstantKind.Primitive && key.Type is not null) {
            return "(" + key.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ")" + key.ToCSharpString();
        }
        return key.ToCSharpString();
    }
}
