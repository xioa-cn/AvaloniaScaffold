using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Scaffold.Authorization.Gen;

[Generator(LanguageNames.CSharp)]
public sealed class DbSetGenerator : IIncrementalGenerator {
    private const string RepositoryNamespace = "Scaffold.Common.Utils.Repository.";
    private static readonly DiagnosticDescriptor InvalidContext = Rule("SDB001", "无效的 DbSet 映射目标");
    private static readonly DiagnosticDescriptor InvalidConfiguration = Rule("SDB002", "无效的 DbSet 映射配置");
    private static readonly DiagnosticDescriptor InvalidEntity = Rule("SDB003", "无法映射实体类型");
    private static readonly DiagnosticDescriptor ConflictingMember = Rule("SDB004", "生成成员名称冲突");

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var contexts = context.SyntaxProvider.ForAttributeWithMetadataName(
            RepositoryNamespace + "DbSetMapperAttribute", static (_, _) => true,
            static (attributeContext, _) => (INamedTypeSymbol)attributeContext.TargetSymbol);
        context.RegisterSourceOutput(context.CompilationProvider.Combine(contexts.Collect()),
            static (production, input) => Generate(production, input.Left, input.Right));
    }

    private static void Generate(SourceProductionContext production, Compilation compilation,
        ImmutableArray<INamedTypeSymbol> contexts) {
        if (contexts.IsDefaultOrEmpty) return;
        var assemblies = new[] { compilation.Assembly }.Concat(compilation.SourceModule.ReferencedAssemblySymbols);
        var entities = assemblies.SelectMany(assembly => EnumerateTypes(assembly.GlobalNamespace))
            .Where(type => type.TypeKind == TypeKind.Class && type.GetAttributes().Any(attribute =>
                attribute.AttributeClass?.ToDisplayString() == RepositoryNamespace + "DbSetModelAttribute" &&
                !attribute.NamedArguments.Any(argument => argument.Key == "IsUsing" && argument.Value.Value is false)))
            .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
            .OrderBy(type => type.ToDisplayString(), StringComparer.Ordinal).ToArray();
        foreach (var context in contexts.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)) {
            production.CancellationToken.ThrowIfCancellationRequested();
            GenerateContext(production, compilation, context, entities);
        }
    }

    private static void GenerateContext(SourceProductionContext production, Compilation compilation,
        INamedTypeSymbol context, INamedTypeSymbol[] candidates) {
        var valid = true;

        void Report(DiagnosticDescriptor rule, string reason) {
            production.ReportDiagnostic(Diagnostic.Create(rule, context.Locations.FirstOrDefault(),
                context.ToDisplayString(), reason));
            valid = false;
        }


        var declarations = new Stack<TypeDeclarationSyntax>();
        for (var current = context; current is not null; current = current.ContainingType) {
            var syntax = current.DeclaringSyntaxReferences
                .Select(reference => reference.GetSyntax(production.CancellationToken))
                .OfType<TypeDeclarationSyntax>().ToArray();
            if (current.IsFileLocal || syntax.Length == 0 ||
                syntax.Any(declaration => !declaration.Modifiers.Any(SyntaxKind.PartialKeyword))) {
                Report(InvalidContext, "目标及外层类型必须是非 file 的 partial 类型：" + current.Name);
            }
            else {
                declarations.Push(syntax[0]);
            }
        }

        var attribute = context.GetAttributes().First(item =>
            item.AttributeClass?.ToDisplayString() == RepositoryNamespace + "DbSetMapperAttribute");
        var setType = attribute.ConstructorArguments.FirstOrDefault().Value as INamedTypeSymbol;
        var mode = 0;
        foreach (var argument in attribute.NamedArguments) {
            if (argument.Key == "SetType") setType = argument.Value.Value as INamedTypeSymbol;
            if (argument.Key == "Entity" && argument.Value.Value is int value) mode = value;
        }

        var dbContext = compilation.GetTypeByMetadataName(mode == 2 ? RepositoryNamespace + "Infrastructure.AppDbContext" : "Microsoft.EntityFrameworkCore.DbContext");
        if (dbContext is null || !MatchesBase(context, dbContext) || context.IsStatic || context.IsRecord)
            Report(InvalidContext, "上下文必须是继承所选 ORM 上下文的 partial class");
        if (setType is null || setType.TypeKind is not (TypeKind.Class or TypeKind.Interface) || mode is < 0 or > 2) {
            Report(InvalidConfiguration, "SetType 必须是类或接口类型，Entity 必须是有效模式");
        }

        if (!valid || setType is null) return;
        var entities = candidates.Where(entity => MatchesBase(entity, setType)).ToArray();
        foreach (var entity in entities) {
            var open = false;
            for (var current = entity; current is not null; current = current.ContainingType) {
                open |= current.Arity > 0 || current.IsFileLocal;
            }

            if (open || entity.IsStatic || !compilation.IsSymbolAccessibleWithin(entity, context) ||
                mode != 1 && !IsPublic(entity) && IsPublic(context)) {
                Report(InvalidEntity, "实体必须是可访问的封闭类，且公开 DbSet 不能暴露非公开类型：" + entity.ToDisplayString());
            }
        }

        var existingNames = new HashSet<string>(StringComparer.Ordinal);
        for (var current = context; current is not null; current = current.BaseType) {
            foreach (var member in current.GetMembers()) existingNames.Add(member.Name);
        }

        if (mode == 0) {
            foreach (var entity in entities) {
                if (entity.Name == context.Name || !existingNames.Add(entity.Name)) {
                    Report(ConflictingMember, "DbSet 属性 '" + entity.Name + "' 与已有成员或其他实体重名");
                }
            }
        }
        else if (mode == 2) {
            if (existingNames.Contains("InitializeTables") || existingNames.Contains("VisitEntityTypes"))
                Report(ConflictingMember, "Code First 生成方法与已有成员重名");
            existingNames.UnionWith(new[] { context.Name, "InitializeTables", "VisitEntityTypes" });
            foreach (var entity in entities) {
                var property = RepositoryPropertyName(entity);
                if (!SyntaxFacts.IsValidIdentifier(property) || property.StartsWith("@", StringComparison.Ordinal) || !existingNames.Add(property))
                    Report(ConflictingMember, "查询属性名无效或重复：" + property);
                if (entity.IsAbstract || !entity.InstanceConstructors.Any(ctor => ctor.Parameters.Length == 0 && ctor.DeclaredAccessibility == Accessibility.Public))
                    Report(InvalidEntity, "SqlSugar 仓储实体必须可通过公开无参构造函数实例化：" + entity.ToDisplayString());
            }
        } else {
            if (compilation.GetTypeByMetadataName(RepositoryNamespace + "IEntityBuilder") is null) {
                Report(InvalidConfiguration, "找不到 IEntityBuilder 接口");
            }

            if (existingNames.Contains("EntityBuilder") || context.Name == "EntityBuilder") {
                Report(ConflictingMember, "已存在 EntityBuilder 成员，不能重复生成");
            }
        }

        if (!valid) return;
        var source = new StringBuilder("#nullable enable\n");
        if (!context.ContainingNamespace.IsGlobalNamespace) {
            source.Append("namespace ").Append(context.ContainingNamespace.ToDisplayString()).AppendLine(" {");
        }

        foreach (var declaration in declarations) {
            var kind = declaration is RecordDeclarationSyntax record
                ? record.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword) ? "record struct" : "record class"
                : declaration.Keyword.Text;
            source.Append(declaration.Modifiers.ToString()).Append(' ').Append(kind).Append(' ')
                .Append(declaration.Identifier.Text).Append(declaration.TypeParameterList?.ToString());
            if (declaration == declarations.Last() && mode == 1) {
                source.Append(" : global::").Append(RepositoryNamespace).Append("IEntityBuilder");
            }

            source.AppendLine(" {");
        }

        if (mode == 0) {
            foreach (var entity in entities) {
                var typeName = entity.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                source.Append("public global::Microsoft.EntityFrameworkCore.DbSet<").Append(typeName)
                    .Append("> @").Append(entity.Name).Append(" => base.Set<").Append(typeName).AppendLine(">();");
            }
        }
        else if (mode == 2) {
            foreach (var entity in entities) {
                var type = entity.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                source.Append("public global::SqlSugar.ISugarQueryable<").Append(type).Append("> @")
                    .Append(RepositoryPropertyName(entity)).Append(" => Database.Queryable<").Append(type).AppendLine(">();");
            }
            foreach (var entity in entities)
                source.Append("[global::System.Diagnostics.CodeAnalysis.DynamicDependency(global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All, typeof(").Append(entity.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).AppendLine("))]");
            source.AppendLine("public void InitializeTables() {");
            foreach (var entity in entities)
                source.Append("Database.CodeFirst.InitTables<").Append(entity.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).AppendLine(">();");
            source.AppendLine("}");
            source.Append("public static void VisitEntityTypes(global::").Append(RepositoryNamespace).AppendLine("IEntityTypeVisitor visitor) {");
            foreach (var entity in entities)
                source.Append("visitor.Visit<").Append(entity.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).AppendLine(">();");
            source.AppendLine("}");
        } else {
            source.AppendLine(
                "public void EntityBuilder(global::Microsoft.EntityFrameworkCore.ModelBuilder modelBuilder) {");
            source.AppendLine(
                "if (modelBuilder is null) throw new global::System.ArgumentNullException(nameof(modelBuilder));");
            foreach (var entity in entities) {
                source.Append("modelBuilder.Entity<")
                    .Append(entity.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)).AppendLine(">();");
            }

            source.AppendLine("}");
        }

        foreach (var declaration in declarations) source.AppendLine("}");
        if (!context.ContainingNamespace.IsGlobalNamespace) source.AppendLine("}");
        var hash = 14695981039346656037UL;
        foreach (var character in context.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)) {
            hash = unchecked((hash ^ character) * 1099511628211UL);
        }

        var name = context.Name.Length <= 60 ? context.Name : context.Name.Substring(0, 60);
        production.AddSource(name + "." + hash.ToString("x16") + ".DbSet.g.cs",
            SourceText.From(SyntaxFactory.ParseCompilationUnit(source.ToString())
                .NormalizeWhitespace(indentation: "    ", eol: "\n").ToFullString() + "\n", Encoding.UTF8));
    }

    private static string RepositoryPropertyName(INamedTypeSymbol entity) => entity.GetAttributes()
        .First(attribute => attribute.AttributeClass?.ToDisplayString() == RepositoryNamespace + "DbSetModelAttribute")
        .NamedArguments.FirstOrDefault(argument => argument.Key == "PropertyName").Value.Value as string ?? entity.Name;

    private static bool MatchesBase(INamedTypeSymbol type, INamedTypeSymbol target) {
        bool Matches(INamedTypeSymbol candidate) => SymbolEqualityComparer.Default.Equals(
            target.IsUnboundGenericType ? candidate.OriginalDefinition : candidate,
            target.IsUnboundGenericType ? target.OriginalDefinition : target);

        if (target.TypeKind == TypeKind.Interface) return type.AllInterfaces.Any(Matches);
        for (var current = type.BaseType; current is not null; current = current.BaseType) {
            if (Matches(current)) return true;
        }

        return false;
    }

    private static bool IsPublic(INamedTypeSymbol type) {
        for (var current = type; current is not null; current = current.ContainingType) {
            if (current.DeclaredAccessibility != Accessibility.Public) return false;
        }

        return true;
    }

    private static IEnumerable<INamedTypeSymbol> EnumerateTypes(INamespaceOrTypeSymbol scope) {
        IEnumerable<INamespaceOrTypeSymbol> members = scope is INamespaceSymbol space
            ? space.GetMembers()
            : ((INamedTypeSymbol)scope).GetTypeMembers();
        foreach (var member in members) {
            if (member is INamedTypeSymbol type) yield return type;
            foreach (var nested in EnumerateTypes(member)) yield return nested;
        }
    }

    private static DiagnosticDescriptor Rule(string id, string title) => new(id, title, "'{0}'：{1}",
        "Scaffold.Authorization", DiagnosticSeverity.Error, true);
}