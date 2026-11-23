using System.Collections.Immutable;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Scaffold.DiProvider.Gen;

public sealed partial class ScaffoldConstructorGenerator {
    private static readonly DiagnosticDescriptor InvalidModuleConfiguration = new(
        "SDI028", "无法生成模块名称常量", "模块 '{0}' 无法生成配置常量：{1}",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor MultipleModules = new(
        "SDI003", "一个项目只能声明一个单例模块",
        "项目 '{0}' 中存在多个 [SingletonModule] 模块：{1}。每个 csproj 最多允许一个，请移除其他类上的 [SingletonModule] 或将其移至独立项目",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor ModuleMustBePartial = new(
        "SDI004", "单例模块必须声明为 partial",
        "无法为模块 '{0}' 生成 Instance：类型 '{1}' 未声明为 partial。请在该类型的所有声明上添加 partial 关键字（例如 partial class {2}）",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor InvalidModule = new(
        "SDI005", "无法生成模块静态单例",
        "模块 '{0}' 无法生成静态 Instance 单例：{1}",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static void GenerateModuleSingleton(SourceProductionContext context, Compilation compilation,
        ImmutableArray<INamedTypeSymbol> candidates) {
        var modules = candidates.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
            .OrderBy(module => module.ToDisplayString(), StringComparer.Ordinal).ToArray();
        if (modules.Length > 1) {
            var names = string.Join("、", modules.Select(module => module.ToDisplayString()));
            foreach (var module in modules) {
                context.ReportDiagnostic(Diagnostic.Create(MultipleModules, ModuleLocation(module), compilation.AssemblyName, names));
            }
            return;
        }
        if (modules.Length == 0) {
            return;
        }

        var moduleType = modules[0];
        var invalid = false;
        var declarations = new Stack<INamedTypeSymbol>();
        for (var current = moduleType; current is not null; current = current.ContainingType) {
            declarations.Push(current);
            foreach (var reference in current.DeclaringSyntaxReferences) {
                if (reference.GetSyntax(context.CancellationToken) is TypeDeclarationSyntax declaration &&
                    !declaration.Modifiers.Any(SyntaxKind.PartialKeyword)) {
                    context.ReportDiagnostic(Diagnostic.Create(ModuleMustBePartial, declaration.Identifier.GetLocation(),
                        moduleType.ToDisplayString(), current.ToDisplayString(), current.Name));
                    invalid = true;
                }
            }
            if (current.TypeKind != TypeKind.Class || current.IsRecord || current.Arity > 0 || current.IsFileLocal) {
                context.ReportDiagnostic(Diagnostic.Create(InvalidModule, ModuleLocation(moduleType), moduleType.ToDisplayString(),
                    "模块及其外层类型必须是非泛型、非 file 的普通 partial class；请移除泛型参数、file 修饰符或改用普通类"));
                invalid = true;
            }
        }

        string? reason = null;
        var constructor = moduleType.InstanceConstructors.FirstOrDefault(candidate => candidate.Parameters.Length == 0);
        if (moduleType.IsAbstract || moduleType.IsStatic) {
            reason = "抽象类或静态类不能创建实例，请移除 abstract/static 修饰符";
        } else if (moduleType.GetMembers("Instance").Length > 0) {
            reason = "已声明名为 Instance 的成员，与生成属性冲突；请删除或重命名该成员";
        } else if (constructor is null) {
            reason = "缺少无参构造函数；请添加无参构造函数（可以是 private），静态单例不从 IServiceProvider 解析构造参数";
        } else if (!constructor.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() ==
            "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute")) {
            for (var baseType = moduleType; baseType is not null; baseType = baseType.BaseType) {
                if (baseType.GetMembers().Any(member => member is IPropertySymbol { IsRequired: true } || member is IFieldSymbol { IsRequired: true })) {
                    reason = "存在 required 成员；请在无参构造函数中初始化这些成员，并为该构造函数添加 [SetsRequiredMembers]";
                    break;
                }
            }
        }
        if (reason is not null) {
            context.ReportDiagnostic(Diagnostic.Create(InvalidModule, ModuleLocation(moduleType), moduleType.ToDisplayString(), reason));
            invalid = true;
        }
        if (invalid) {
            return;
        }

        var source = new StringBuilder("#nullable enable\n");
        var indentLevel = 0;
        if (!moduleType.ContainingNamespace.IsGlobalNamespace) {
            source.Append("namespace ").Append(moduleType.ContainingNamespace.ToDisplayString()).AppendLine(" {");
            indentLevel++;
        }
        foreach (var declaration in declarations) {
            source.Append(' ', indentLevel * 4)
                .Append(declaration.IsStatic ? "static partial class @" : "partial class @")
                .Append(declaration.Name).AppendLine(" {");
            indentLevel++;
        }
        var typeName = moduleType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        if (constructor!.IsImplicitlyDeclared) {
            source.Append(' ', indentLevel * 4).Append("private @").Append(moduleType.Name).AppendLine("() { }");
            source.AppendLine();
        }
        source.Append(' ', indentLevel * 4).Append("public static ").Append(typeName).Append(" Instance { get; } = new ")
            .Append(typeName).AppendLine("();");
        foreach (var declaration in declarations) {
            indentLevel--;
            source.Append(' ', indentLevel * 4).AppendLine("}");
        }
        if (!moduleType.ContainingNamespace.IsGlobalNamespace) {
            source.AppendLine("}");
        }
        context.AddSource("SingletonModule.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));
        GenerateModuleConfiguration(compilation, moduleType, context.CancellationToken,
            context.ReportDiagnostic, context.AddSource);
    }

    private static void GenerateModuleConfiguration(Compilation compilation, INamedTypeSymbol moduleType,
        CancellationToken cancellationToken, Action<Diagnostic> reportDiagnostic, Action<string, SourceText> addSource) {
        var attribute = moduleType.GetAttributes().FirstOrDefault(candidate => candidate.AttributeClass?.ToDisplayString() ==
            "Scaffold.DiProvider.Attributes.ModuleNameAttribute");
        if (attribute is null) {
            return;
        }
        var moduleName = attribute.ConstructorArguments.FirstOrDefault().Value as string;
        string? configuredClassName = null;
        foreach (var argument in attribute.NamedArguments) {
            if (argument.Key == "ModuleName") {
                moduleName = argument.Value.Value as string;
            } else if (argument.Key == "GeneratorClassName") {
                configuredClassName = argument.Value.Value as string;
            }
        }
        var assemblyName = new string((compilation.AssemblyName ?? "Assembly")
            .Where(character => char.IsLetterOrDigit(character) || character == '_').ToArray());
        if (assemblyName.Length == 0) {
            assemblyName = "Assembly";
        }
        if (!SyntaxFacts.IsIdentifierStartCharacter(assemblyName[0])) {
            assemblyName = "_" + assemblyName;
        }
        var className = string.IsNullOrWhiteSpace(configuredClassName) ? assemblyName + "Cfg" : configuredClassName!;
        string? reason = null;
        if (string.IsNullOrWhiteSpace(moduleName)) {
            reason = "ModuleName 必须是非空模块名称";
        } else if (!SyntaxFacts.IsValidIdentifier(className) || SyntaxFacts.GetKeywordKind(className) != SyntaxKind.None || className == "Module") {
            reason = "GeneratorClassName 必须是合法的类名，且不能与 Module 常量同名";
        } else if (moduleType.ContainingNamespace.GetMembers(className).Any()) {
            reason = "命名空间内已存在 '" + className + "'，请重命名冲突的类型或命名空间";
        }
        if (reason is not null) {
            reportDiagnostic(Diagnostic.Create(InvalidModuleConfiguration,
                attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation() ?? ModuleLocation(moduleType),
                moduleType.ToDisplayString(), reason));
            return;
        }
        var source = new StringBuilder("#nullable enable\n");
        if (!moduleType.ContainingNamespace.IsGlobalNamespace) {
            source.Append("namespace ").Append(moduleType.ContainingNamespace.ToDisplayString()).AppendLine(" {");
        }
        source.Append("public static class ").Append(className).AppendLine(" {");
        source.Append("public const string Module = ").Append(SymbolDisplay.FormatLiteral(moduleName!, true)).AppendLine(";");
        source.AppendLine("}");
        if (!moduleType.ContainingNamespace.IsGlobalNamespace) {
            source.AppendLine("}");
        }
        var formattedSource = SyntaxFactory.ParseCompilationUnit(source.ToString())
            .NormalizeWhitespace(indentation: "    ", eol: "\n").ToFullString() + "\n";
        addSource("ModuleCfg.g.cs", SourceText.From(formattedSource, Encoding.UTF8));
    }

    internal static Compilation WithModuleConfiguration(Compilation compilation, CancellationToken cancellationToken) {
        var modules = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var tree in compilation.SyntaxTrees) {
            var semanticModel = compilation.GetSemanticModel(tree);
            foreach (var declaration in tree.GetRoot(cancellationToken).DescendantNodes().OfType<TypeDeclarationSyntax>()) {
                if (declaration.AttributeLists.Count == 0) {
                    continue;
                }
                if (semanticModel.GetDeclaredSymbol(declaration, cancellationToken) is INamedTypeSymbol type &&
                    type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() ==
                        "Scaffold.DiProvider.Gen.SingletonModuleAttribute")) {
                    modules.Add(type);
                }
            }
        }
        if (modules.Count != 1) {
            return compilation;
        }
        var module = modules.Single();
        var options = module.DeclaringSyntaxReferences.First().SyntaxTree.Options as CSharpParseOptions;
        var result = compilation;
        GenerateModuleConfiguration(compilation, module, cancellationToken, static _ => { },
            (hintName, source) => result = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(source, options,
                cancellationToken: cancellationToken)));
        return result;
    }

    private static Location? ModuleLocation(INamedTypeSymbol module) {
        return module.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() ==
            "Scaffold.DiProvider.Gen.SingletonModuleAttribute")?.ApplicationSyntaxReference?.GetSyntax().GetLocation()
            ?? module.Locations.FirstOrDefault();
    }
}
