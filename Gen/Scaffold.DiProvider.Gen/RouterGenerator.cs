using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Scaffold.DiProvider.Gen;

[Generator(LanguageNames.CSharp)]
public sealed class RouterGenerator : IIncrementalGenerator {
    private const string AttributeName = "Scaffold.DiProvider.Attributes.RouterGenAttribute";
    private const string ModuleBaseName = "Scaffold.Mvvm.Module.ScaffoldModule";

    private static readonly DiagnosticDescriptor InvalidTarget = new(
        "SDI017", "路由生成特性标记位置错误",
        "方法 '{0}' 不能使用 RouterGen：只能标记重写 ScaffoldModule.OnInitialized 的方法",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor InvalidConfiguration = new(
        "SDI018", "路由生成配置无效",
        "方法 '{0}' 无法生成路由常量：{1}",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor InvalidRoute = new(
        "SDI019", "无法生成路由常量",
        "无法为 Register 调用生成路由常量：{0}",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var methods = context.SyntaxProvider.ForAttributeWithMetadataName(
            AttributeName,
            static (_, _) => true,
            static (attributeContext, _) => attributeContext.TargetSymbol);
        context.RegisterSourceOutput(context.CompilationProvider.Combine(methods.Collect()),
            static (sourceContext, input) => Generate(sourceContext, input.Left, input.Right));
    }

    private static void Generate(SourceProductionContext context, Compilation compilation,
        ImmutableArray<ISymbol> candidates) {
        if (candidates.IsDefaultOrEmpty) {
            return;
        }
        compilation = ScaffoldConstructorGenerator.WithModuleConfiguration(compilation, context.CancellationToken);
        var generatedNames = new HashSet<string>(StringComparer.Ordinal);
        var moduleBase = compilation.GetTypeByMetadataName(ModuleBaseName);
        var index = 0;
        foreach (var candidate in candidates.Distinct(SymbolEqualityComparer.Default)
                     .OrderBy(symbol => symbol.ToDisplayString(), StringComparer.Ordinal)) {
            context.CancellationToken.ThrowIfCancellationRequested();
            var declaration = candidate.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(context.CancellationToken);
            var rebound = declaration is null ? candidate : compilation.GetSemanticModel(declaration.SyntaxTree)
                .GetDeclaredSymbol(declaration, context.CancellationToken);
            if (rebound is not IMethodSymbol method || !OverridesInitialization(method, moduleBase)) {
                context.ReportDiagnostic(Diagnostic.Create(InvalidTarget, candidate.Locations.FirstOrDefault(),
                    candidate.ToDisplayString()));
                continue;
            }

            var attribute = method.GetAttributes()
                .First(item => item.AttributeClass?.ToDisplayString() == AttributeName);
            var providerType = attribute.ConstructorArguments.ElementAtOrDefault(0).Value as INamedTypeSymbol;
            var moduleRouter = attribute.ConstructorArguments.ElementAtOrDefault(1).Value as string;
            foreach (var argument in attribute.NamedArguments) {
                if (argument.Key == "RouterProviderType") {
                    providerType = argument.Value.Value as INamedTypeSymbol;
                }
                else if (argument.Key == "ModuleRouter") {
                    moduleRouter = argument.Value.Value as string;
                }
            }

            var className = moduleRouter + "GenRoute";
            if (string.IsNullOrWhiteSpace(moduleRouter) || !IsIdentifier(className) ||
                providerType is null || providerType.TypeKind is not (TypeKind.Interface or TypeKind.Class) ||
                providerType.IsUnboundGenericType || providerType.IsStatic) {
                ReportConfiguration(context, method, "ModuleRouter 必须组成合法类名，RouterProviderType 必须是封闭的服务类或接口");
                continue;
            }

            var namespaceSymbol = method.ContainingNamespace;
            var namespaceName = namespaceSymbol.IsGlobalNamespace ? null : namespaceSymbol.ToDisplayString();
            var qualifiedName = namespaceName is null ? className : namespaceName + "." + className;
            if (namespaceSymbol.GetTypeMembers(className).Any() || !generatedNames.Add(qualifiedName)) {
                ReportConfiguration(context, method, $"生成类型 '{qualifiedName}' 与已有类型或其他 RouterGen 声明重名");
                continue;
            }

            var routes = new SortedSet<string>(StringComparer.Ordinal);
            var invalid = false;
            foreach (var reference in method.DeclaringSyntaxReferences) {
                var methodDeclaration = reference.GetSyntax(context.CancellationToken);
                var semanticModel = compilation.GetSemanticModel(methodDeclaration.SyntaxTree);
                foreach (var invocationSyntax in methodDeclaration.DescendantNodes().OfType<InvocationExpressionSyntax>()) {
                    if (semanticModel.GetOperation(invocationSyntax, context.CancellationToken) is not
                            IInvocationOperation invocation ||
                        invocation.TargetMethod.Name != "Register" ||
                        invocation.Instance?.Type is not { } receiverType ||
                        !compilation.ClassifyCommonConversion(receiverType, providerType).IsImplicit) {
                        continue;
                    }

                    var routeArgument =
                        invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Ordinal == 0);
                    var constant = routeArgument?.Value.ConstantValue;
                    if (routeArgument?.Parameter?.Type.SpecialType != SpecialType.System_String ||
                        !constant.HasValue || !constant.Value.HasValue || constant.Value.Value is not string route ||
                        !IsIdentifier(route) || route == className) {
                        context.ReportDiagnostic(Diagnostic.Create(InvalidRoute, invocationSyntax.GetLocation(),
                            "第一个参数必须是编译期常量字符串，且内容必须是合法字段名、不能与生成类同名"));
                        invalid = true;
                        continue;
                    }

                    routes.Add(route);
                }
            }

            if (invalid) {
                continue;
            }

            var source = new StringBuilder();
            if (namespaceName is not null) {
                source.Append("namespace ").Append(namespaceName).AppendLine(" {");
            }

            var indent = namespaceName is null ? string.Empty : "    ";
            source.Append(indent).Append("public static class ").Append(EscapeIdentifier(className)).AppendLine(" {");
            foreach (var route in routes) {
                source.Append(indent).Append("    public const string ").Append(EscapeIdentifier(route)).Append(" = ")
                    .Append(SymbolDisplay.FormatLiteral(route, true)).AppendLine(";");
            }

            source.Append(indent).AppendLine("}");
            if (namespaceName is not null) {
                source.AppendLine("}");
            }

            context.AddSource($"RouterGen.{index++}.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        }
    }

    private static bool OverridesInitialization(IMethodSymbol method, INamedTypeSymbol? moduleBase) {
        if (moduleBase is null || method.Name != "OnInitialized" || method.IsStatic || !method.IsOverride) {
            return false;
        }

        for (var current = method.OverriddenMethod; current is not null; current = current.OverriddenMethod) {
            if (SymbolEqualityComparer.Default.Equals(current.ContainingType, moduleBase)) {
                return true;
            }
        }

        return false;
    }

    private static bool IsIdentifier(string value) =>
        value.Length > 0 && value[0] != '@' &&
        (SyntaxFacts.IsValidIdentifier(value) || SyntaxFacts.GetKeywordKind(value) != SyntaxKind.None);

    private static string EscapeIdentifier(string value) =>
        SyntaxFacts.GetKeywordKind(value) != SyntaxKind.None ||
        SyntaxFacts.GetContextualKeywordKind(value) != SyntaxKind.None
            ? "@" + value
            : value;

    private static void ReportConfiguration(SourceProductionContext context, IMethodSymbol method, string reason) =>
        context.ReportDiagnostic(Diagnostic.Create(InvalidConfiguration, method.Locations.FirstOrDefault(),
            method.ToDisplayString(), reason));
}