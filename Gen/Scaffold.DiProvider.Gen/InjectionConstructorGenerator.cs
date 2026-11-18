using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Scaffold.DiProvider.Gen;

[Generator(LanguageNames.CSharp)]
public sealed class InjectionConstructorGenerator : IIncrementalGenerator {
    private const string AttributeNamespace = "Scaffold.DependencyInjection.Attributes.";
    private const string DiNamespace = "global::Microsoft.Extensions.DependencyInjection.";

    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions |
                                  SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private static readonly DiagnosticDescriptor InvalidType = Rule("SDI020", "无法生成自动注入类型");
    private static readonly DiagnosticDescriptor InvalidConstructor = Rule("SDI021", "无效的自动注入构造函数");
    private static readonly DiagnosticDescriptor InvalidInjection = Rule("SDI022", "无效的自动注入字段");
    private static readonly DiagnosticDescriptor InvalidProperty = Rule("SDI023", "无效的构造函数注入属性");
    private static readonly DiagnosticDescriptor InvalidField = Rule("SDI024", "无效的构造函数注入字段");
    private static readonly DiagnosticDescriptor MissingContainer = Rule("SDI025", "自动注入必须指定容器");
    private static readonly DiagnosticDescriptor InvalidLazy = Rule("SDI026", "无效的延迟注入类型");
    private static readonly DiagnosticDescriptor InvalidParameter = Rule("SDI027", "构造函数注入参数不匹配");

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var types = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is TypeDeclarationSyntax declaration &&
                                declaration.Members.Any(member => member.AttributeLists.Count > 0),
            static (syntaxContext, cancellationToken) =>
                syntaxContext.SemanticModel.GetDeclaredSymbol((TypeDeclarationSyntax)syntaxContext.Node,
                    cancellationToken));
        context.RegisterSourceOutput(context.CompilationProvider.Combine(types.Collect()),
            static (sourceContext, input) => Generate(sourceContext, input.Left, input.Right));
    }

    private static void Generate(SourceProductionContext context, Compilation compilation,
        ImmutableArray<INamedTypeSymbol?> types) {
        if (types.IsDefaultOrEmpty) {
            return;
        }
        compilation = ScaffoldConstructorGenerator.WithModuleConfiguration(compilation, context.CancellationToken);
        var seen = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var candidate in types) {
            context.CancellationToken.ThrowIfCancellationRequested();
            var declaration = candidate?.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(context.CancellationToken);
            var type = declaration is null ? candidate : compilation.GetSemanticModel(declaration.SyntaxTree)
                .GetDeclaredSymbol(declaration, context.CancellationToken) as INamedTypeSymbol;
            if (type is null || !seen.Add(type)) {
                continue;
            }

            var members = type.GetMembers().Where(member =>
                Attribute(member, "InjectAttribute") is not null ||
                Attribute(member, "FromConstructorPropertyAttribute") is not null ||
                Attribute(member, "FromConstructorFieldAttribute") is not null).ToArray();
            var constructors = type.InstanceConstructors.Where(constructor =>
                constructor.PartialDefinitionPart is null &&
                Attribute(constructor, "InjectionConstructorAttribute") is not null).ToArray();
            if (members.Length == 0 && constructors.Length == 0) {
                continue;
            }

            GenerateType(context, compilation, type, members, constructors);
        }
    }

    private static void GenerateType(SourceProductionContext context, Compilation compilation,
        INamedTypeSymbol type, ISymbol[] members, IMethodSymbol[] constructors) {
        var valid = true;

        void Report(DiagnosticDescriptor rule, ISymbol symbol, string reason) {
            context.ReportDiagnostic(Diagnostic.Create(rule, symbol.Locations.FirstOrDefault(), symbol.Name, reason));
            valid = false;
        }

        var declarations = new Stack<TypeDeclarationSyntax>();
        for (var current = type; current is not null; current = current.ContainingType) {
            var syntax = current.DeclaringSyntaxReferences
                .Select(reference => reference.GetSyntax(context.CancellationToken))
                .OfType<TypeDeclarationSyntax>().FirstOrDefault();
            if (syntax is null || current.IsFileLocal || current.DeclaringSyntaxReferences.Any(reference =>
                    reference.GetSyntax(context.CancellationToken) is TypeDeclarationSyntax declaration &&
                    !declaration.Modifiers.Any(SyntaxKind.PartialKeyword))) {
                Report(InvalidType, current, "类型及外层类型必须声明为 partial，且不能是 file 类型");
            }
            else {
                declarations.Push(syntax);
            }
        }

        if (type.TypeKind != TypeKind.Class || type.IsStatic || type.IsRecord ||
            type.DeclaringSyntaxReferences.Any(reference => reference.GetSyntax(context.CancellationToken) is
                ClassDeclarationSyntax { ParameterList: not null })) {
            Report(InvalidType, type, "仅支持不含主构造函数的非 static partial class");
        }

        var constructor = constructors.Length == 1 ? constructors[0] : null;
        var constructorSyntax = constructor?.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(context.CancellationToken))
            .OfType<ConstructorDeclarationSyntax>().FirstOrDefault();
        if (constructor is null) {
            Report(InvalidConstructor, type, "必须且只能声明一个标记 [InjectionConstructor] 的构造函数");
        }
        else if (constructorSyntax is null || !constructor.IsPartialDefinition ||
                 constructor.PartialImplementationPart is not null || constructorSyntax.Body is not null ||
                 constructorSyntax.ExpressionBody is not null || constructorSyntax.Initializer is not null ||
                 constructor.IsExtern) {
            Report(InvalidConstructor, constructor, "必须是尚无实现的 partial 构造函数声明，以分号结束且不含构造函数初始化器");
        }

        var injectionAssignments = new List<string>();
        var parameterAssignments = new List<string>();
        foreach (var member in members.OrderBy(member => member.Name, StringComparer.Ordinal)) {
            var injection = Attribute(member, "InjectAttribute");
            var propertyAttribute = Attribute(member, "FromConstructorPropertyAttribute");
            var fieldAttribute = Attribute(member, "FromConstructorFieldAttribute");
            if (injection is not null) {
                if (member is not IFieldSymbol field || !field.IsReadOnly || field.IsStatic || field.IsConst ||
                    !field.Name.StartsWith("_", StringComparison.Ordinal) || propertyAttribute is not null ||
                    fieldAttribute is not null) {
                    Report(InvalidInjection, member, "[Inject] 只能用于以 _ 开头的实例 readonly 字段，且不能与构造参数注入特性混用");
                    continue;
                }

                var container = Attribute(field, "FromContainerAttribute");
                if (container is null) {
                    Report(MissingContainer, field, "[Inject] 必须同时使用 [FromContainer(\"模块名\")]");
                }

                var lazy = injection.NamedArguments.Any(argument =>
                    argument.Key == "Lazy" && argument.Value.Value is true);
                var serviceType = field.Type;
                if (lazy) {
                    if (field.Type is not INamedTypeSymbol wrapper ||
                        wrapper.OriginalDefinition.MetadataName != "Voluntarily`1" ||
                        wrapper.ContainingNamespace.ToDisplayString() != "Scaffold.DependencyInjection.Attributes") {
                        Report(InvalidLazy, field, "[Inject(Lazy = true)] 的字段类型必须是 Voluntarily<T>");
                        continue;
                    }

                    serviceType = wrapper.TypeArguments[0];
                }

                if (serviceType.IsRefLikeType ||
                    serviceType.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer or TypeKind.Error) {
                    Report(InvalidInjection, field, "字段服务类型不能是 ref struct、指针或无法解析的类型");
                    continue;
                }

                if (container is null) {
                    continue;
                }

                var provider = "global::Scaffold.DependencyInjection.Extensions.ScaffoldDiCollection.ServiceProvider(" +
                               StringArgument(container, "ContainerName") + ")!";
                var serviceKey = Attribute(field, "InjectKeyAttribute");
                var resolution = serviceKey is null
                    ? DiNamespace + "ServiceProviderServiceExtensions.GetService<" + TypeName(serviceType) + ">(" +
                      provider + ")!"
                    : DiNamespace + "ServiceProviderKeyedServiceExtensions.GetKeyedService<" + TypeName(serviceType) +
                      ">(" +
                      provider + ", " + StringArgument(serviceKey, "Key") + ")!";
                if (lazy) {
                    resolution = "new " + TypeName(field.Type) + "(() => " + resolution + ")";
                }

                injectionAssignments.Add("this." + Identifier(field.Name) + " = " + resolution + ";");
                continue;
            }

            ITypeSymbol targetType;
            string parameterName;
            if (propertyAttribute is not null) {
                if (member is not IPropertySymbol property || !char.IsUpper(property.Name[0]) || property.IsStatic ||
                    property.IsIndexer || property.SetMethod is null || property.ReturnsByRef ||
                    property.ReturnsByRefReadonly ||
                    fieldAttribute is not null) {
                    Report(InvalidProperty, member, "[FromConstructorProperty] 只能用于大写字母开头且具有 set/init 的实例属性");
                    continue;
                }

                targetType = property.Type;
                parameterName = char.ToLowerInvariant(property.Name[0]) + property.Name.Substring(1);
            }
            else {
                if (member is not IFieldSymbol field || field.IsStatic || field.IsConst ||
                    !field.Name.StartsWith("_", StringComparison.Ordinal) || field.Name.Length == 1) {
                    Report(InvalidField, member, "[FromConstructorField] 只能用于以 _ 开头且后面有名称的实例字段");
                    continue;
                }

                targetType = field.Type;
                parameterName = field.Name.Substring(1);
            }

            if (constructor is null) {
                continue;
            }

            var parameter = constructor.Parameters.FirstOrDefault(candidate => candidate.Name == parameterName);
            if (parameter is null || parameter.RefKind == RefKind.Out ||
                !compilation.ClassifyConversion(parameter.Type, targetType).IsImplicit) {
                Report(InvalidParameter, member, "构造函数必须包含可隐式赋值给此成员的非 out 参数 '" + parameterName + "'");
                continue;
            }

            parameterAssignments.Add("this." + Identifier(member.Name) + " = " + Identifier(parameter.Name) + ";");
        }

        if (!valid || constructor is null || constructorSyntax is null) {
            return;
        }

        var source = new StringBuilder("#nullable enable\n");
        if (!type.ContainingNamespace.IsGlobalNamespace) {
            source.Append("namespace ").Append(type.ContainingNamespace.ToDisplayString()).AppendLine(" {");
        }

        foreach (var declaration in declarations) {
            var kind = declaration is RecordDeclarationSyntax record
                ? record.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword) ? "record struct" : "record class"
                : declaration.Keyword.Text;
            source.Append(declaration.Modifiers.ToString()).Append(' ').Append(kind).Append(' ')
                .Append(declaration.Identifier.Text).Append(declaration.TypeParameterList?.ToString()).AppendLine(" {");
        }

        var parameters = constructorSyntax.ParameterList.Parameters.Select((parameter, index) => parameter
            .WithAttributeLists(default).WithDefault(null)
            .WithType(SyntaxFactory.ParseTypeName(TypeName(constructor.Parameters[index].Type)))
            .NormalizeWhitespace().ToFullString());
        source.Append(constructorSyntax.Modifiers.ToString()).Append(' ').Append(Identifier(type.Name))
            .Append('(').Append(string.Join(", ", parameters)).AppendLine(") {");
        foreach (var assignment in injectionAssignments.Concat(parameterAssignments)) {
            source.Append("    ").AppendLine(assignment);
        }

        if (type.AllInterfaces.Any(contract =>
                contract.ToDisplayString() == AttributeNamespace + "IAutomaticGeneration")) {
            source.AppendLine(
                "    ((global::Scaffold.DependencyInjection.Attributes.IAutomaticGeneration)this).ConstructionInitialization();");
        }

        source.AppendLine("}");
        foreach (var declaration in declarations) {
            source.AppendLine("}");
        }

        if (!type.ContainingNamespace.IsGlobalNamespace) {
            source.AppendLine("}");
        }

        var identity = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var hash = 14695981039346656037UL;
        foreach (var character in identity) {
            hash = unchecked((hash ^ character) * 1099511628211UL);
        }

        var typeName = type.Name.Length <= 60 ? type.Name : type.Name.Substring(0, 60);
        var formattedSource = SyntaxFactory.ParseCompilationUnit(source.ToString())
            .NormalizeWhitespace(indentation: "    ", eol: "\n").ToFullString() + "\n";
        context.AddSource(typeName + "." + hash.ToString("x16") + ".Injection.g.cs",
            SourceText.From(formattedSource, Encoding.UTF8));
    }

    private static DiagnosticDescriptor Rule(string id, string title) => new(id, title, "'{0}'：{1}",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    private static AttributeData? Attribute(ISymbol symbol, string name) => symbol.GetAttributes()
        .FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == AttributeNamespace + name);

    private static string StringArgument(AttributeData attribute, string propertyName) {
        var value = attribute.ConstructorArguments.FirstOrDefault().Value;
        foreach (var argument in attribute.NamedArguments) {
            if (argument.Key == propertyName) {
                value = argument.Value.Value;
            }
        }

        return value is string text ? SymbolDisplay.FormatLiteral(text, true) : "null";
    }

    private static string TypeName(ITypeSymbol type) => type.ToDisplayString(TypeFormat);

    private static string Identifier(string name) => "@" + name;
}