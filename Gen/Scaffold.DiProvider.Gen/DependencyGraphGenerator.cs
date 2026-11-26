using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Scaffold.DiProvider.Gen;

[Generator(LanguageNames.CSharp)]
public sealed class DependencyGraphGenerator : IIncrementalGenerator {
    private static readonly DiagnosticDescriptor InvalidOutput = new("SDI032", "无法输出依赖清单", "{0}",
        "Scaffold.DependencyInjection", DiagnosticSeverity.Error, true);

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var targets = context.SyntaxProvider.ForAttributeWithMetadataName("Scaffold.DependencyInjection.Attributes.DependencyGraphAttribute",
            static (_, _) => true, static (item, _) => item.Attributes[0]).Collect();
        var directory = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.ProjectDir", out var path) ||
            options.GlobalOptions.TryGetValue("build_property.MSBuildProjectDirectory", out path) ? path : null);
        context.RegisterSourceOutput(context.CompilationProvider.Combine(targets).Combine(directory),
            static (output, input) => Generate(output, input.Left.Left, input.Left.Right, input.Right));
    }

    private static void Generate(SourceProductionContext context, Compilation compilation, ImmutableArray<AttributeData> targets, string? directory) {
        string? report = null;
        foreach (var attribute in targets) {
            var location = attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation();
            var path = attribute.NamedArguments.Any(pair => pair.Key == "RelativePath")
                ? attribute.NamedArguments.First(pair => pair.Key == "RelativePath").Value.Value as string : "./DependencyGraph.md";
            try {
                if (string.IsNullOrWhiteSpace(directory)) throw new IOException("缺少项目目录，请公开 MSBuildProjectDirectory 编译器属性。");
                if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) || !string.Equals(Path.GetExtension(path), ".md", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("RelativePath 必须是项目内 Markdown 文件的相对路径。");
                var root = Path.GetFullPath(directory!).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                var fullPath = Path.GetFullPath(Path.Combine(root, path));
                if (!fullPath.StartsWith(root, Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                    throw new IOException("RelativePath 不能指向项目目录之外。");
#pragma warning disable RS1035
                if (!File.Exists(fullPath)) throw new IOException($"请先手动创建依赖清单文件：{fullPath}；生成器不会创建文件或目录。");
                for (var part = fullPath; part.Length >= root.Length; part = Path.GetDirectoryName(part)!)
                    if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0) throw new IOException("RelativePath 不能经过符号链接。");
#pragma warning restore RS1035
                report ??= BuildReport(compilation, context.CancellationToken);
                using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
                using var reader = new StreamReader(stream, Encoding.UTF8, true, 4096, true);
                if (reader.ReadToEnd() == report) continue;
                var bytes = Encoding.UTF8.GetBytes(report);
                stream.Position = 0;
                stream.Write(bytes, 0, bytes.Length);
                stream.SetLength(bytes.Length);
            } catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                context.ReportDiagnostic(Diagnostic.Create(InvalidOutput, location, error.Message));
            }
        }
    }

    private static string BuildReport(Compilation original, CancellationToken token) {
        var originalTrees = new HashSet<SyntaxTree>(original.SyntaxTrees);
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new ScaffoldConstructorGenerator().AsSourceGenerator(), new RouterGenerator().AsSourceGenerator() },
            parseOptions: (CSharpParseOptions)original.SyntaxTrees.First().Options);
        driver.RunGeneratorsAndUpdateCompilation(original, out var compilation, out _, token);
        var services = new SortedSet<string>(StringComparer.Ordinal);
        var pages = new SortedSet<string>(StringComparer.Ordinal);
        var routes = new SortedSet<string>(StringComparer.Ordinal);
        var calls = new List<(IMethodSymbol Owner, IInvocationOperation Call, bool Generated)>();
        var called = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var navigation = compilation.GetTypeByMetadataName("Scaffold.Mvvm.Navigation.INavigationService");
        var routeProviders = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        if (navigation != null) routeProviders.Add(navigation);
        var control = compilation.GetTypeByMetadataName("Avalonia.Controls.Control");
        foreach (var tree in compilation.SyntaxTrees) {
            var model = compilation.GetSemanticModel(tree);
            var generated = !originalTrees.Contains(tree);
            var root = tree.GetRoot(token);
            foreach (var declaration in root.DescendantNodes().OfType<MethodDeclarationSyntax>().Where(item => item.AttributeLists.Count != 0)) {
                if (model.GetDeclaredSymbol(declaration, token) is not { } symbol) continue;
                foreach (var attribute in symbol.GetAttributes()) {
                    var provider = attribute.AttributeClass?.ToDisplayString() switch {
                        "Scaffold.Mvvm.Navigation.RouteRegisterAttribute" => attribute.NamedArguments.FirstOrDefault(pair => pair.Key == "RegisterType").Value.Value,
                        "Scaffold.DiProvider.Attributes.RouterGenAttribute" => attribute.NamedArguments.FirstOrDefault(pair => pair.Key == "RouterProviderType").Value.Value ?? attribute.ConstructorArguments.FirstOrDefault().Value,
                        _ => null
                    };
                    if (provider is ITypeSymbol type) routeProviders.Add(type);
                }
            }
            foreach (var syntax in root.DescendantNodes().OfType<InvocationExpressionSyntax>()) {
                if (model.GetOperation(syntax, token) is not IInvocationOperation call || model.GetEnclosingSymbol(syntax.SpanStart, token) is not IMethodSymbol owner) continue;
                calls.Add((owner.OriginalDefinition, call, generated));
                if (!generated) called.Add((call.TargetMethod.ReducedFrom ?? call.TargetMethod).OriginalDefinition);
            }
        }
        bool changed;
        do {
            changed = false;
            foreach (var entry in calls.Where(entry => entry.Generated && called.Contains(entry.Owner)))
                changed |= called.Add((entry.Call.TargetMethod.ReducedFrom ?? entry.Call.TargetMethod).OriginalDefinition);
        } while (changed);

        var prefixes = new Dictionary<string, string>(StringComparer.Ordinal);
        string Alias(string prefix) {
            if (!prefixes.TryGetValue(prefix, out var alias)) prefixes.Add(prefix, alias = $"N{prefixes.Count + 1}");
            return alias;
        }
        string Display(string value) {
            var dot = value.LastIndexOf('.');
            return Code(dot > 0 && value.Split('.').All(Microsoft.CodeAnalysis.CSharp.SyntaxFacts.IsValidIdentifier)
                ? Alias(value.Substring(0, dot)) + "." + value.Substring(dot + 1) : value);
        }
        foreach (var (owner, call, generated) in calls) {
            var method = call.TargetMethod;
            string Source() => Code(Alias(owner.ContainingType.ToDisplayString()) + "." + owner.Name) +
                (!generated ? "" : called.Contains(owner) ? " ✓" : " ○");
            IArgumentOperation? Arg(string name) => call.Arguments.FirstOrDefault(arg => arg.Parameter?.Name == name);
            IOperation? Operand(string name) {
                var value = Arg(name)?.Value;
                while (value is IConversionOperation conversion) value = conversion.Operand;
                return value;
            }
            string Value(string name) => Operand(name) switch {
                null => "—", ITypeOfOperation typeOf => typeOf.TypeOperand.ToDisplayString(),
                { ConstantValue: { HasValue: true } constant } => constant.Value?.ToString() ?? "—", var value => value.Syntax.ToString()
            };
            string TypeAt(int index, string fallback) => method.TypeArguments.Length > index ? method.TypeArguments[index].ToDisplayString() : Value(fallback);
            if (method.ContainingType.ToDisplayString() is "Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions" or "Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions" &&
                (method.Name.StartsWith("Add", StringComparison.Ordinal) || method.Name.StartsWith("TryAdd", StringComparison.Ordinal)) &&
                new[] { "Singleton", "Scoped", "Transient" }.Any(lifetime => method.Name.EndsWith(lifetime, StringComparison.Ordinal))) {
                var service = TypeAt(0, "serviceType");
                var implementation = TypeAt(1, "implementationType");
                if (implementation == "—") implementation = Arg("implementationFactory") != null ? Value("implementationFactory") : Arg("implementationInstance") != null ? Value("implementationInstance") : service;
                var serviceKey = Value("serviceKey");
                services.Add($"| {Display(implementation)} | {(service == implementation ? "自身" : Display(service))} | {Code(method.Name)} | {Code(serviceKey)} | {Source()} |");
                var type = method.TypeArguments.LastOrDefault() ?? (Operand("implementationType") as ITypeOfOperation)?.TypeOperand ?? (Operand("serviceType") as ITypeOfOperation)?.TypeOperand;
                if (type != null && control != null && compilation.ClassifyCommonConversion(type, control).IsImplicit)
                    pages.Add($"| {Display(type.ToDisplayString())} | {Display(service)} | {Code(serviceKey)} | {Source()} |");
            } else if ((method.Name == "Register" || method.Name == "RegisterViewModel" && method.Arity == 3) && routeProviders.OfType<ITypeSymbol>().Any(provider => compilation.ClassifyCommonConversion(call.Instance?.Type ?? method.ContainingType, provider).IsImplicit)) {
                var page = TypeAt(1, "viewType");
                if (page == "—" && Arg("factory") != null) page = "工厂：" + Value("factory");
                var targetName = method.Parameters.FirstOrDefault()?.Name ?? "target";
                var viewModel = method.Name == "RegisterViewModel" ? method.TypeArguments[2].ToDisplayString() : "—";
                routes.Add($"| {Code(Value(targetName))} | {Display(page)} | {Display(viewModel)} | {Code(Value("containerName"))} | {Code(Value("serviceKey"))} | {Code(Value("viewModelKey"))} | {Source()} |");
            }
        }
        var report = new StringBuilder().AppendLine("> 本文件由代码生成器 `DependencyGraphGenerator` 自动生成，请勿手动修改。").AppendLine()
            .Append("# 容器依赖清单：").AppendLine(original.AssemblyName).AppendLine()
            .AppendLine("来源：无标记为手写；✓ 为生成扩展有调用点；○ 为未发现调用点。仅统计本项目，不代表运行时已执行。");
        void Section(string title, IEnumerable<string> rows, params string[] columns) {
            report.AppendLine().Append("## ").Append(title).Append("（").Append(rows.Count()).AppendLine(" 条）").AppendLine();
            report.Append("| ").Append(string.Join(" | ", columns)).AppendLine(" |");
            report.Append("| ").Append(string.Join(" | ", columns.Select(_ => "---"))).AppendLine(" |");
            foreach (var row in rows) report.AppendLine(row);
        }
        if (prefixes.Count != 0) {
            report.AppendLine().AppendLine("## 名称简写").AppendLine();
            foreach (var pair in prefixes.OrderBy(pair => pair.Value.Length).ThenBy(pair => pair.Value, StringComparer.Ordinal))
                report.Append("- ").Append(pair.Value).Append("：").AppendLine(Code(pair.Key));
        }
        Section("容器服务", services, "实现 / 工厂", "服务", "注册方式", "键", "来源");
        Section("页面 / 视图控件", pages, "页面", "服务", "键", "来源");
        Section("导航路由", routes, "目标", "页面 / 工厂", "ViewModel", "容器", "页面键", "ViewModel 键", "来源");
        return report.ToString().Replace("\r\n", "\n");
    }

    private static string Code(string text) {
        var value = text.Replace("`", "′").Replace("|", "\\|").Replace("\r", "").Replace("\n", " ");
        const int width = 52;
        var parts = new List<string>();
        for (var start = 0; start < value.Length;) {
            var length = Math.Min(width, value.Length - start);
            if (start + length < value.Length) {
                var boundary = value.LastIndexOfAny(new[] { '.', ',', ' ', ')' }, start + length - 1, length);
                if (boundary >= start) length = boundary - start + 1;
                else {
                    for (var offset = length; offset > 0; offset--) {
                        if (!char.IsUpper(value[start + offset]) || !char.IsLower(value[start + offset - 1])) continue;
                        length = offset;
                        break;
                    }
                    if (char.IsHighSurrogate(value[start + length - 1])) length--;
                }
            }
            parts.Add("`" + value.Substring(start, length) + "`");
            start += length;
        }
        return string.Join("<br>", parts);
    }
}