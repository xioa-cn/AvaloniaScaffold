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
    private const string RegisterAttributeName = "Scaffold.Mvvm.Navigation.RouteRegisterAttribute";
    private const string PageAttributeName = "Scaffold.Mvvm.Navigation.PageRouterAttribute`2";
    private static readonly DiagnosticDescriptor InvalidRegistration = new(
        "SDI031", "路由注册配置无效", "{0}", "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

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
        var registrations = context.SyntaxProvider.ForAttributeWithMetadataName(RegisterAttributeName,
            static (_, _) => true, static (attributeContext, _) => attributeContext.TargetSymbol);
        var pages = context.SyntaxProvider.ForAttributeWithMetadataName(PageAttributeName,
            static (_, _) => true, static (attributeContext, _) => attributeContext.TargetSymbol);
        var candidates = methods.Collect().Combine(registrations.Collect()).Select(static (pair, _) => pair.Left.AddRange(pair.Right));
        context.RegisterSourceOutput(context.CompilationProvider.Combine(candidates).Combine(pages.Collect()),
            static (sourceContext, input) => Generate(sourceContext, input.Left.Left, input.Left.Right, input.Right));
    }

    private static void Generate(SourceProductionContext context, Compilation compilation,
        ImmutableArray<ISymbol> candidates, ImmutableArray<ISymbol> pages) {
        if (candidates.IsDefaultOrEmpty && pages.IsDefaultOrEmpty) {
            return;
        }
        compilation = ScaffoldConstructorGenerator.WithModuleConfiguration(compilation, context.CancellationToken);
        var generatedNames = new HashSet<string>(StringComparer.Ordinal);
        var moduleBase = compilation.GetTypeByMetadataName(ModuleBaseName);
        var extensionSignatures = new HashSet<string>(StringComparer.Ordinal);
        var hintNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pageCalls = ReadPages(context, compilation, pages, hintNames);
        foreach (var candidate in candidates.Distinct(SymbolEqualityComparer.Default)
                     .OrderBy(symbol => symbol.ToDisplayString(), StringComparer.Ordinal)) {
            context.CancellationToken.ThrowIfCancellationRequested();
            var declaration = candidate.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(context.CancellationToken);
            var rebound = declaration is null ? candidate : compilation.GetSemanticModel(declaration.SyntaxTree)
                .GetDeclaredSymbol(declaration, context.CancellationToken);
            if (rebound is not IMethodSymbol method || !OverridesInitialization(method, moduleBase)) {
                if (candidate.GetAttributes().Any(item => item.AttributeClass?.ToDisplayString() == AttributeName))
                    context.ReportDiagnostic(Diagnostic.Create(InvalidTarget, candidate.Locations.FirstOrDefault(), candidate.ToDisplayString()));
                if (candidate.GetAttributes().Any(item => item.AttributeClass?.ToDisplayString() == RegisterAttributeName))
                    context.ReportDiagnostic(Diagnostic.Create(InvalidRegistration, candidate.Locations.FirstOrDefault(),
                        "RouteRegister 只能标记重写 ScaffoldModule.OnInitialized 的方法"));
                continue;
            }

            var attributes = method.GetAttributes();
            var registration = attributes.FirstOrDefault(item => item.AttributeClass?.ToDisplayString() == RegisterAttributeName);
            var receiver = registration == null ? null : EmitRegistration(context, compilation, method, registration, pageCalls, extensionSignatures, hintNames);
            var attribute = attributes.FirstOrDefault(item => item.AttributeClass?.ToDisplayString() == AttributeName);
            if (attribute == null) continue;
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
            if (receiver != null && compilation.ClassifyCommonConversion(receiver, providerType).IsImplicit) {
                foreach (var page in pageCalls) {
                    if (IsIdentifier(page.Key) && page.Key != className) routes.Add(page.Key);
                    else {
                        context.ReportDiagnostic(Diagnostic.Create(InvalidRoute, method.Locations.FirstOrDefault(), $"PageRouter.Target '{page.Key}' 不能作为 {className} 的字段名"));
                        invalid = true;
                    }
                }
            }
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

            AddFormattedSource(context, hintNames, method.ContainingType.Name + ".Routes", source);
        }
    }

    private static SortedDictionary<string, string> ReadPages(SourceProductionContext context, Compilation compilation, ImmutableArray<ISymbol> pages, HashSet<string> hintNames) {
        var calls = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var definition = compilation.GetTypeByMetadataName(PageAttributeName);
        var navigationAware = compilation.GetTypeByMetadataName("Scaffold.Mvvm.Navigation.INavigationAware");
        var control = compilation.GetTypeByMetadataName("Avalonia.Controls.Control");
        foreach (var candidate in pages.Distinct(SymbolEqualityComparer.Default).OrderBy(symbol => symbol.ToDisplayString(), StringComparer.Ordinal)) {
            var syntax = candidate.DeclaringSyntaxReferences[0].GetSyntax(context.CancellationToken);
            if (compilation.GetSemanticModel(syntax.SyntaxTree).GetDeclaredSymbol(syntax, context.CancellationToken) is not INamedTypeSymbol owner) continue;
            var attribute = owner.GetAttributes().FirstOrDefault(item => SymbolEqualityComparer.Default.Equals(item.AttributeClass?.OriginalDefinition, definition));
            if (attribute?.AttributeClass is not { } type) continue;
            var implementation = type.TypeArguments[1];
            var aware = owner.AllInterfaces.Any(contract => SymbolEqualityComparer.Default.Equals(contract, navigationAware));
            var pageContract = compilation.GetTypeByMetadataName("Scaffold.Mvvm.Navigation.IPageViewModel`1")?.Construct(implementation);
            var isPageModel = owner.AllInterfaces.Any(contract => SymbolEqualityComparer.Default.Equals(contract, pageContract));
            if (!SymbolEqualityComparer.Default.Equals(owner, implementation) &&
                !(control != null && compilation.ClassifyCommonConversion(owner, control) is { IsReference: true, IsImplicit: true }) &&
                !aware && !isPageModel) {
                context.ReportDiagnostic(Diagnostic.Create(InvalidRegistration, attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation(),
                    "PageRouter 应标记在页面或实现 INavigationAware 的类上"));
                continue;
            }
            var conversion = compilation.ClassifyCommonConversion(implementation, type.TypeArguments[0]);
            if (!implementation.IsReferenceType || !type.TypeArguments[0].IsReferenceType ||
                !(conversion.IsIdentity || conversion.IsImplicit && conversion.IsReference)) {
                context.ReportDiagnostic(Diagnostic.Create(InvalidRegistration, attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation(),
                    "PageRouter 的第二个泛型参数必须是可赋值给第一个参数的页面类型，而不是页面的 ViewModel"));
                continue;
            }
            var target = Named(attribute, "Target").Value as string;
            var container = Named(attribute, "ContainerName");
            var key = Named(attribute, "ServiceKey");
            if (string.IsNullOrWhiteSpace(target) || target!.IndexOfAny(new[] { '?', '#' }) >= 0 ||
                attribute.NamedArguments.Any(pair => pair.Value.Kind == TypedConstantKind.Error)) {
                context.ReportDiagnostic(Diagnostic.Create(InvalidRegistration, syntax.GetLocation(), "PageRouter 需要有效的 Target 及常量注册参数"));
                continue;
            }
            if (calls.ContainsKey(target)) {
                context.ReportDiagnostic(Diagnostic.Create(InvalidRegistration, syntax.GetLocation(), $"PageRouter.Target '{target}' 重复"));
                continue;
            }
            string TypeName(int index) => type.TypeArguments[index].ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            string Literal(object? value) => value is string text ? SymbolDisplay.FormatLiteral(text, true) : "null";
            var arguments = $"{Literal(target)}, {Literal(container.Value)}, {Literal(key.Value)}";
            if ((aware || isPageModel) && control != null && !compilation.ClassifyCommonConversion(owner, control).IsImplicit) {
                var pageConversion = compilation.ClassifyCommonConversion(implementation, control);
                if (!(pageConversion.IsIdentity || pageConversion is { IsImplicit: true, IsReference: true })) {
                    context.ReportDiagnostic(Diagnostic.Create(InvalidRegistration, syntax.GetLocation(), "IPageViewModel 的页面类型必须继承 Avalonia.Controls.Control"));
                    continue;
                }
                if (!isPageModel) {
                    EmitPageViewModel(context, owner, (TypeDeclarationSyntax)syntax, TypeName(1), hintNames);
                }
                var vm = owner.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                calls.Add(target, $"navigationService.RegisterViewModel<{TypeName(0)}, {TypeName(1)}, {vm}>({arguments}, {Literal(Named(attribute, "ViewModelKey").Value)});");
            } else {
                calls.Add(target, $"navigationService.Register<{TypeName(0)}, {TypeName(1)}>({arguments});");
            }
        }
        return calls;
    }

    private static TypedConstant Named(AttributeData attribute, string name) => attribute.NamedArguments.FirstOrDefault(pair => pair.Key == name).Value;

    private static void EmitPageViewModel(SourceProductionContext context, INamedTypeSymbol owner, TypeDeclarationSyntax declaration, string page, HashSet<string> hintNames) {
        var declarations = declaration.AncestorsAndSelf().OfType<TypeDeclarationSyntax>().Reverse().ToArray();
        var invalid = declarations.FirstOrDefault(item => !item.Modifiers.Any(SyntaxKind.PartialKeyword) || item.Modifiers.Any(SyntaxKind.FileKeyword));
        if (invalid != null || owner.GetMembers("BindingPage").Length != 0) {
            context.ReportDiagnostic(Diagnostic.Create(InvalidRegistration, declaration.Identifier.GetLocation(), invalid == null
                ? "BindingPage 已存在；如需自定义绑定，请显式实现 IPageViewModel<TPage>"
                : $"生成 IPageViewModel 需要 '{invalid.Identifier.Text}' 为非 file 的 partial 类型"));
            return;
        }
        var source = new StringBuilder("#nullable enable\n");
        if (!owner.ContainingNamespace.IsGlobalNamespace) source.Append("namespace ").Append(owner.ContainingNamespace.ToDisplayString()).AppendLine(";");
        foreach (var item in declarations) {
            var kind = item is RecordDeclarationSyntax record ? "record " + record.ClassOrStructKeyword.Text : item.Keyword.Text;
            source.Append("partial ").Append(kind).Append(' ').Append(item.Identifier.Text).Append(item.TypeParameterList?.ToString());
            if (item == declaration) source.Append(" : global::Scaffold.Mvvm.Navigation.IPageViewModel<").Append(page).Append(">, global::Scaffold.Mvvm.Navigation.INavigationPageBinding");
            source.AppendLine(" {");
        }
        source.Append("public ").Append(page).AppendLine("? BindingPage { get; private set; }");
        source.Append("void global::Scaffold.Mvvm.Navigation.INavigationPageBinding.BindPage(global::Avalonia.Controls.Control page) => BindingPage = page as ").Append(page).AppendLine(";");
        foreach (var item in declarations) source.AppendLine("}");
        AddFormattedSource(context, hintNames, owner.Name + ".PageViewModel", source);
    }

    private static void AddFormattedSource(SourceProductionContext context, HashSet<string> names, string stem, StringBuilder source) {
        var name = stem;
        for (var suffix = 2; !names.Add(name); suffix++) name = $"{stem}.{suffix}";
        var formatted = SyntaxFactory.ParseCompilationUnit(source.ToString()).NormalizeWhitespace(indentation: "    ", eol: "\n");
        context.AddSource(name + ".g.cs", SourceText.From(formatted.ToFullString() + "\n", Encoding.UTF8));
    }

    private static INamedTypeSymbol? EmitRegistration(SourceProductionContext context, Compilation compilation, IMethodSymbol method,
        AttributeData attribute, SortedDictionary<string, string> calls, HashSet<string> signatures, HashSet<string> hintNames) {
        var receiver = attribute.NamedArguments.Any(pair => pair.Key == "RegisterType") ? Named(attribute, "RegisterType").Value as INamedTypeSymbol
            : compilation.GetTypeByMetadataName("Scaffold.Mvvm.Navigation.INavigationService");
        var name = attribute.NamedArguments.Any(pair => pair.Key == "RegisterMethod") ? Named(attribute, "RegisterMethod").Value as string : "NavigateRegister";
        var ns = method.ContainingNamespace.IsGlobalNamespace ? null : method.ContainingNamespace.ToDisplayString();
        var typeName = method.ContainingType.Name + "RouteExtensions";
        if (receiver == null || receiver.TypeKind is not (TypeKind.Interface or TypeKind.Class) || receiver.IsStatic || receiver.IsUnboundGenericType ||
            name == null || !IsIdentifier(name) || name == typeName || method.ContainingNamespace.GetTypeMembers(typeName).Any() ||
            !signatures.Add($"{ns}|{receiver.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}|{name}")) {
            context.ReportDiagnostic(Diagnostic.Create(InvalidRegistration, method.Locations.FirstOrDefault(), "RegisterType 或 RegisterMethod 无效，或与已有声明重名"));
            return null;
        }
        var indent = ns == null ? "" : "    ";
        var source = new StringBuilder();
        if (ns != null) source.Append("namespace ").Append(ns).AppendLine(" {");
        source.Append(indent).Append("internal static partial class ").Append(typeName).AppendLine(" {");
        source.Append(indent).Append("    public static void ").Append(EscapeIdentifier(name)).Append("(this ")
            .Append(receiver.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).AppendLine(" navigationService) {");
        foreach (var call in calls.Values) source.Append(indent).Append("        ").AppendLine(call);
        source.Append(indent).AppendLine("    }").Append(indent).AppendLine("}");
        if (ns != null) source.AppendLine("}");
        AddFormattedSource(context, hintNames, method.ContainingType.Name + ".RouteRegister", source);
        return receiver;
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