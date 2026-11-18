using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Scaffold.DiProvider.Gen;

[Generator(LanguageNames.CSharp)]
public sealed class ScaffoldViewGenerator : IIncrementalGenerator {
    private const string AttributeName = "Scaffold.DiProvider.Attributes.ScaffoldViewAttribute<TDataContext>";
    private const string InterfaceName = "global::Scaffold.DiProvider.Attributes.IScaffoldDataContext";
    private const string GeneratorName = "Scaffold.DiProvider.Gen.ScaffoldViewGenerator";

    private static readonly DiagnosticDescriptor MustBePartial = new(
        "SDI014", "视图类型必须声明为 partial",
        "无法为视图 '{0}' 实现 IScaffoldDataContext：类型 '{1}' 必须声明为 partial",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor InvalidView = new(
        "SDI015", "无法生成视图数据上下文",
        "无法为视图 '{0}' 实现 IScaffoldDataContext：{1}",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor PropertiesRequired = new(
        "SDI016", "属性绑定需要 IProperties",
        "视图 '{0}' 指定了 PropertyName，但数据上下文类型 '{1}' 未实现 IProperties；请实现该接口或为 partial 类添加 [PropertiesSource]",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var views = context.SyntaxProvider.ForAttributeWithMetadataName(
            "Scaffold.DiProvider.Attributes.ScaffoldViewAttribute`1",
            static (node, _) => node is TypeDeclarationSyntax,
            static (attributeContext, _) => (INamedTypeSymbol)attributeContext.TargetSymbol);
        context.RegisterSourceOutput(views.Combine(context.CompilationProvider),
            static (sourceContext, input) => Generate(sourceContext, input.Left, input.Right));
    }

    private static void Generate(SourceProductionContext context, INamedTypeSymbol view, Compilation compilation) {
        if (view.TypeKind != TypeKind.Class || view.IsStatic) {
            ReportInvalid(context, view, "目标必须是非静态类");
            return;
        }

        var declarations = new Stack<TypeDeclarationSyntax>();
        var invalid = false;
        for (var current = view; current is not null; current = current.ContainingType) {
            foreach (var reference in current.DeclaringSyntaxReferences) {
                if (reference.GetSyntax(context.CancellationToken) is TypeDeclarationSyntax declaration &&
                    !declaration.Modifiers.Any(SyntaxKind.PartialKeyword)) {
                    context.ReportDiagnostic(Diagnostic.Create(MustBePartial, declaration.Identifier.GetLocation(),
                        view.ToDisplayString(), current.ToDisplayString()));
                    invalid = true;
                }
            }
            if (current.IsFileLocal) {
                ReportInvalid(context, view, "视图及其外层类型不能使用 file 修饰符");
                invalid = true;
            }
            declarations.Push((TypeDeclarationSyntax)current.DeclaringSyntaxReferences[0].GetSyntax(context.CancellationToken));
        }
        if (invalid) {
            return;
        }

        var attribute = view.GetAttributes().First(item => item.AttributeClass?.OriginalDefinition.ToDisplayString() == AttributeName);
        var dataContextType = attribute.AttributeClass!.TypeArguments[0];
        var propertyName = attribute.NamedArguments.FirstOrDefault(argument => argument.Key == "PropertyName").Value.Value as string;
        var keyed = attribute.ConstructorArguments.FirstOrDefault().Value as string;
        var usesProperty = !string.IsNullOrEmpty(propertyName);
        var dataContext = FindDataContext(view);
        if (dataContext is null || dataContext.IsStatic || dataContext.IsIndexer ||
            dataContext.GetMethod is null || !compilation.IsSymbolAccessibleWithin(dataContext.GetMethod, view) ||
            dataContext.SetMethod is null || dataContext.SetMethod.IsInitOnly ||
            !compilation.IsSymbolAccessibleWithin(dataContext.SetMethod, view)) {
            ReportInvalid(context, view, "必须声明或继承可访问且可读写的实例 DataContext 属性（不能只有 get、set 或 init）");
            return;
        }
        if (usesProperty && !SupportsProperties(dataContextType, compilation, context.CancellationToken)) {
            context.ReportDiagnostic(Diagnostic.Create(PropertiesRequired, view.Locations.FirstOrDefault(),
                view.ToDisplayString(), dataContextType.ToDisplayString()));
            return;
        }
        var assignedType = usesProperty ? compilation.GetSpecialType(SpecialType.System_Object) : dataContextType;
        if (!compilation.ClassifyConversion(assignedType, dataContext.Type).IsImplicit) {
            ReportInvalid(context, view, $"无法将 '{assignedType.ToDisplayString()}' 隐式赋值给 DataContext 类型 '{dataContext.Type.ToDisplayString()}'");
            return;
        }

        var contract = compilation.GetTypeByMetadataName("Scaffold.DiProvider.Attributes.IScaffoldDataContext");
        var generateSetter = !HasUserImplementation(view, contract, "SetDataContext");
        var generateGetter = !HasUserImplementation(view, contract, "GetDataContext");
        if (!generateSetter && !generateGetter) { return; }

        var source = new StringBuilder("#nullable enable\n");
        if (!view.ContainingNamespace.IsGlobalNamespace) {
            source.Append("namespace ").Append(view.ContainingNamespace.ToDisplayString()).AppendLine(" {");
        }
        foreach (var declaration in declarations) {
            foreach (var modifier in declaration.Modifiers) {
                source.Append(modifier.Text).Append(' ');
            }
            source.Append(declaration is RecordDeclarationSyntax record
                ? record.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword) ? "record struct " : "record class "
                : declaration.Keyword.Text + " ");
            source.Append(declaration.Identifier.Text).Append(declaration.TypeParameterList?.ToString());
            if (declaration == declarations.Last()) {
                source.Append(" : ").Append(InterfaceName);
            }
            source.AppendLine(" {");
        }
        if (generateSetter) {
            source.AppendLine("/// <summary>使用页面所属容器解析并设置数据上下文。</summary>");
            source.AppendLine("/// <param name=\"serviceProvider\">页面所属模块容器，用于解析特性指定的 ViewModel 类型及可选服务键。</param>");
            source.Append("[global::System.CodeDom.Compiler.GeneratedCode(")
                .Append(SymbolDisplay.FormatLiteral(GeneratorName, true)).AppendLine(", \"1.0.0.0\")]");
            source.Append("void ").Append(InterfaceName).AppendLine(".SetDataContext(global::System.IServiceProvider serviceProvider) {");
            source.Append("var viewModel = global::Microsoft.Extensions.DependencyInjection.")
                .Append(keyed is null ? "ServiceProviderServiceExtensions.GetRequiredService<" : "ServiceProviderKeyedServiceExtensions.GetRequiredKeyedService<")
                .Append(dataContextType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).Append(">(serviceProvider");
            if (keyed is not null) {
                source.Append(", ").Append(SymbolDisplay.FormatLiteral(keyed, true));
            }
            source.AppendLine(");");
            source.Append("this.DataContext = ");
            if (usesProperty) {
                source.Append("((global::Scaffold.DiProvider.Attributes.IProperties)viewModel).Properties(")
                    .Append(SymbolDisplay.FormatLiteral(propertyName!, true)).AppendLine(");");
            } else {
                source.AppendLine("viewModel;");
            }
            source.AppendLine("}");
        }
        if (generateGetter) {
            source.AppendLine("/// <summary>返回页面实际使用的数据上下文。</summary>");
            source.AppendLine("/// <returns>当前 DataContext，包括 PropertyName 映射后的值；尚未设置时可能为 null。</returns>");
            source.Append("[global::System.CodeDom.Compiler.GeneratedCode(")
                .Append(SymbolDisplay.FormatLiteral(GeneratorName, true)).AppendLine(", \"1.0.0.0\")]");
            source.Append("object? ").Append(InterfaceName).AppendLine(".GetDataContext() => this.DataContext;");
        }
        foreach (var declaration in declarations) {
            source.AppendLine("}");
        }
        if (!view.ContainingNamespace.IsGlobalNamespace) {
            source.AppendLine("}");
        }
        var hintName = string.Concat(view.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
            .Select(character => char.IsLetterOrDigit(character) ? character.ToString() : "_" + ((int)character).ToString("X4")));
        var formattedSource = SyntaxFactory.ParseCompilationUnit(source.ToString())
            .NormalizeWhitespace(indentation: "    ", eol: "\n").ToFullString();
        context.AddSource(hintName + ".ScaffoldView.g.cs", SourceText.From(formattedSource + "\n", Encoding.UTF8));
    }

    /// <summary>按成员检查用户实现，避免只实现设置方法时遗漏生成读取方法。</summary>
    /// <param name="view">待生成接口实现的视图类型符号。</param>
    /// <param name="contract">当前编译中的 IScaffoldDataContext 接口符号。</param>
    /// <param name="methodName">要检查的接口方法名称。</param>
    /// <returns>当前视图自身存在非本生成器提供的接口实现时返回 true。</returns>
    private static bool HasUserImplementation(INamedTypeSymbol view, INamedTypeSymbol? contract, string methodName) {
        var method = contract?.GetMembers(methodName).OfType<IMethodSymbol>().FirstOrDefault();
        return method is not null && view.FindImplementationForInterfaceMember(method) is ISymbol implementation &&
            SymbolEqualityComparer.Default.Equals(implementation.ContainingType, view) &&
            !implementation.GetAttributes().Any(item =>
                item.AttributeClass?.ToDisplayString() == "System.CodeDom.Compiler.GeneratedCodeAttribute" &&
                item.ConstructorArguments.Length > 0 && item.ConstructorArguments[0].Value is string name && name == GeneratorName);
    }

    private static IPropertySymbol? FindDataContext(INamedTypeSymbol view) {
        for (var current = view; current is not null; current = current.BaseType) {
            var members = current.GetMembers("DataContext");
            if (members.Length > 0) {
                return members.OfType<IPropertySymbol>().FirstOrDefault();
            }
        }
        return null;
    }

    private static bool SupportsProperties(ITypeSymbol type, Compilation compilation, CancellationToken cancellationToken) {
        var contract = compilation.GetTypeByMetadataName("Scaffold.DiProvider.Attributes.IProperties");
        if (SymbolEqualityComparer.Default.Equals(type, contract) ||
            type.AllInterfaces.Any(item => SymbolEqualityComparer.Default.Equals(item, contract))) {
            return true;
        }
        for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType) {
            if (current.TypeKind != TypeKind.Class || current.IsStatic || !current.GetAttributes().Any(attribute =>
                    attribute.AttributeClass?.ToDisplayString() == "Scaffold.DiProvider.Attributes.PropertiesSourceAttribute")) {
                continue;
            }
            var canGenerate = true;
            for (var containing = current; containing is not null; containing = containing.ContainingType) {
                if (containing.IsFileLocal || containing.DeclaringSyntaxReferences.Length == 0 ||
                    containing.DeclaringSyntaxReferences.Any(reference =>
                        reference.GetSyntax(cancellationToken) is not TypeDeclarationSyntax declaration ||
                        !declaration.Modifiers.Any(SyntaxKind.PartialKeyword))) {
                    canGenerate = false;
                    break;
                }
            }
            if (canGenerate) {
                return true;
            }
        }
        return false;
    }

    private static void ReportInvalid(SourceProductionContext context, INamedTypeSymbol view, string reason) {
        context.ReportDiagnostic(Diagnostic.Create(InvalidView, view.Locations.FirstOrDefault(), view.ToDisplayString(), reason));
    }
}