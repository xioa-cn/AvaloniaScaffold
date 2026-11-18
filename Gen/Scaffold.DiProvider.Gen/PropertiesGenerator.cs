using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Scaffold.DiProvider.Gen;

[Generator(LanguageNames.CSharp)]
public sealed class PropertiesGenerator : IIncrementalGenerator {
    private const string InterfaceName = "global::Scaffold.DiProvider.Attributes.IProperties";
    private const string GeneratorName = "Scaffold.DiProvider.Gen.PropertiesGenerator";

    private static readonly DiagnosticDescriptor MustBePartial = new(
        "SDI011", "属性访问类型必须声明为 partial",
        "无法为 '{0}' 实现 IProperties：类型 '{1}' 必须声明为 partial",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor InvalidType = new(
        "SDI012", "无法生成属性访问接口",
        "无法为 '{0}' 实现 IProperties：{1}",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static readonly DiagnosticDescriptor UnsupportedProperty = new(
        "SDI013", "属性不能作为 object 返回",
        "属性 '{0}' 的类型不能转换为 object，已跳过该属性",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Warning, true);

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var types = context.SyntaxProvider.ForAttributeWithMetadataName(
            "Scaffold.DiProvider.Attributes.PropertiesSourceAttribute",
            static (node, _) => node is TypeDeclarationSyntax,
            static (attributeContext, _) => (INamedTypeSymbol)attributeContext.TargetSymbol);
        context.RegisterSourceOutput(types.Combine(context.CompilationProvider),
            static (sourceContext, input) => Generate(sourceContext, input.Left, input.Right));
    }

    private static void Generate(SourceProductionContext context, INamedTypeSymbol type, Compilation compilation) {
        if (type.TypeKind != TypeKind.Class || type.IsStatic) {
            context.ReportDiagnostic(Diagnostic.Create(InvalidType, type.Locations.FirstOrDefault(),
                type.ToDisplayString(), "目标必须是非静态类"));
            return;
        }

        var declarations = new Stack<TypeDeclarationSyntax>();
        var invalid = false;
        for (var current = type; current is not null; current = current.ContainingType) {
            foreach (var reference in current.DeclaringSyntaxReferences) {
                if (reference.GetSyntax(context.CancellationToken) is TypeDeclarationSyntax declaration &&
                    !declaration.Modifiers.Any(SyntaxKind.PartialKeyword)) {
                    context.ReportDiagnostic(Diagnostic.Create(MustBePartial, declaration.Identifier.GetLocation(),
                        type.ToDisplayString(), current.ToDisplayString()));
                    invalid = true;
                }
            }
            if (current.IsFileLocal) {
                context.ReportDiagnostic(Diagnostic.Create(InvalidType, current.Locations.FirstOrDefault(),
                    type.ToDisplayString(), "目标及其外层类型不能使用 file 修饰符"));
                invalid = true;
            }
            declarations.Push((TypeDeclarationSyntax)current.DeclaringSyntaxReferences[0].GetSyntax(context.CancellationToken));
        }
        if (invalid) {
            return;
        }

        var contract = compilation.GetTypeByMetadataName("Scaffold.DiProvider.Attributes.IProperties");
        var contractMethod = contract?.GetMembers("Properties").OfType<IMethodSymbol>().FirstOrDefault();
        if (contractMethod is not null && type.FindImplementationForInterfaceMember(contractMethod) is ISymbol implementation &&
            SymbolEqualityComparer.Default.Equals(implementation.ContainingType, type) &&
            !implementation.GetAttributes().Any(attribute =>
                attribute.AttributeClass?.ToDisplayString() == "System.CodeDom.Compiler.GeneratedCodeAttribute" &&
                attribute.ConstructorArguments.Length > 0 &&
                attribute.ConstructorArguments[0].Value is string generatorName && generatorName == GeneratorName)) {
            return;
        }

        var source = new StringBuilder("#nullable enable\n");
        if (!type.ContainingNamespace.IsGlobalNamespace) {
            source.Append("namespace ").Append(type.ContainingNamespace.ToDisplayString()).AppendLine(" {");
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

        source.Append("[global::System.CodeDom.Compiler.GeneratedCode(")
            .Append(SymbolDisplay.FormatLiteral(GeneratorName, true)).AppendLine(", \"1.0.0.0\")]");
        source.Append("object? ").Append(InterfaceName).AppendLine(".Properties(string propertyName) {");
        source.AppendLine("switch (propertyName) {");
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var current = type; current is not null; current = current.BaseType) {
            context.CancellationToken.ThrowIfCancellationRequested();
            foreach (var member in current.GetMembers().OrderBy(member => member.Name, StringComparer.Ordinal)) {
                if (!names.Add(member.Name) || member is not IPropertySymbol property || property.IsIndexer ||
                    property.GetMethod is null || property.ExplicitInterfaceImplementations.Length > 0 ||
                    !compilation.IsSymbolAccessibleWithin(property.GetMethod, type)) {
                    continue;
                }
                if (property.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() ==
                        "Scaffold.DiProvider.Attributes.ExcludedPropertySourceAttribute")) {
                    continue;
                }
                if (property.Type.IsRefLikeType || property.Type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer ||
                    property.Type is ITypeParameterSymbol { AllowsRefLikeType: true }) {
                    context.ReportDiagnostic(Diagnostic.Create(UnsupportedProperty, property.Locations.FirstOrDefault(),
                        property.ToDisplayString()));
                    continue;
                }
                var receiver = property.IsStatic
                    ? property.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                    : "this";
                source.Append("case ").Append(SymbolDisplay.FormatLiteral(property.Name, true))
                    .Append(": return ").Append(receiver).Append(".@").Append(property.Name).AppendLine(";");
            }
        }
        source.AppendLine("default: return null;");
        source.AppendLine("}");
        source.AppendLine("}");
        foreach (var declaration in declarations) {
            source.AppendLine("}");
        }
        if (!type.ContainingNamespace.IsGlobalNamespace) {
            source.AppendLine("}");
        }

        var hintName = string.Concat(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
            .Select(character => char.IsLetterOrDigit(character) ? character.ToString() : "_" + ((int)character).ToString("X4")));
        var formattedSource = SyntaxFactory.ParseCompilationUnit(source.ToString())
            .NormalizeWhitespace(indentation: "    ", eol: "\n")
            .ToFullString();
        context.AddSource(hintName + ".Properties.g.cs", SourceText.From(formattedSource + "\n", Encoding.UTF8));
    }
}