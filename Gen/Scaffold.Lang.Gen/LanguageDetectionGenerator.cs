using System.Collections.Immutable;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Scaffold.Lang.Gen;

[Generator(LanguageNames.CSharp)]
public sealed class LanguageDetectionGenerator : IIncrementalGenerator {
    private static readonly DiagnosticDescriptor Duplicate = new("SLANG001", "重复的语言资源声明",
        "每个项目只能使用一次 LanguageDetection 特性", "Localization", DiagnosticSeverity.Error, true);
    private static readonly DiagnosticDescriptor Invalid = new("SLANG002", "无效的语言资源配置",
        "{0}", "Localization", DiagnosticSeverity.Error, true);
    private static readonly DiagnosticDescriptor Missing = new("SLANG003", "语言资源缺少翻译",
        "语言 '{0}' 缺少 {1} 个键，例如 {2}。优先回退到 '{3}'，默认语言也缺项时显示键名。", "Localization", DiagnosticSeverity.Warning, true);

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var declarations = context.SyntaxProvider.ForAttributeWithMetadataName(
            "Scaffold.Mvvm.Mvvm.LanguageDetectionAttribute", static (_, _) => true,
            static (target, _) => (Symbol: target.TargetSymbol, Attribute: target.Attributes[0])).Collect();
        var files = context.AdditionalTextsProvider.Where(static file =>
            string.Equals(Path.GetExtension(file.Path), ".json", StringComparison.OrdinalIgnoreCase)).Collect();
        var directory = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.MSBuildProjectDirectory", out var path) ? path : null);
        context.RegisterSourceOutput(declarations.Combine(files).Combine(directory), static (output, input) =>
            Generate(output, input.Left.Left, input.Left.Right, input.Right));
    }

    private static void Generate(SourceProductionContext output,
        ImmutableArray<(ISymbol Symbol, AttributeData Attribute)> declarations, ImmutableArray<AdditionalText> files,
        string? projectDirectory) {
        if (declarations.IsEmpty) return;
        if (declarations.Length > 1) {
            foreach (var declaration in declarations)
                output.ReportDiagnostic(Diagnostic.Create(Duplicate, declaration.Attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation()));
            return;
        }

        var (symbol, attribute) = declarations[0];
        var location = attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation();
        string? name = "LangSource", source = "Locales";
        var singleton = true;
        var fallback = "en_us";
        foreach (var argument in attribute.NamedArguments) {
            switch (argument.Key) {
                case "Generator": name = argument.Value.Value as string; break;
                case "Source": source = argument.Value.Value as string; break;
                case "DefaultLanguage": fallback = (argument.Value.Value as string ?? "").Trim().Replace('-', '_').ToLowerInvariant(); break;
                case "Instance": singleton = argument.Value.Value is true; break;
            }
        }

        try {
            if (name is null || !SyntaxFacts.IsValidIdentifier(name) || name.StartsWith("@", StringComparison.Ordinal) ||
                (singleton && name == "Instance") || symbol.ContainingNamespace.GetMembers(name).Any())
                throw new FormatException($"生成类名 '{name}' 无效或已被占用。");
            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrEmpty(projectDirectory))
                throw new FormatException("需要有效的 Source 和编译器可见属性 MSBuildProjectDirectory。");
            var directory = Path.GetFullPath(Path.Combine(projectDirectory!, source!)).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var comparison = Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var resources = files.Where(file => string.Equals(Path.GetDirectoryName(Path.GetFullPath(file.Path)), directory, comparison))
                .OrderBy(file => file.Path, StringComparer.Ordinal).ToArray();
            if (resources.Length == 0) throw new FormatException($"'{source}' 下没有作为 AdditionalFiles 输入的 JSON 文件。");

            var values = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var schema = new Dictionary<string, bool>(StringComparer.Ordinal);
            var propertyPaths = new Dictionary<string, string>(StringComparer.Ordinal);
            var languages = new SortedDictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            foreach (var file in resources) {
                var language = Path.GetFileNameWithoutExtension(file.Path).Trim().Replace('-', '_').ToLowerInvariant();
                if (languages.ContainsKey(language)) throw new FormatException($"重复的语言文件: {file.Path}");
                var translations = languages[language] = new Dictionary<string, string>(StringComparer.Ordinal);
                var text = file.GetText(output.CancellationToken) ?? throw new FormatException($"无法读取 {file.Path}。");
                try {
                    using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(text.ToString()), XmlDictionaryReaderQuotas.Max);
                    var root = XElement.Load(reader, LoadOptions.PreserveWhitespace);
                    if ((string?)root.Attribute("type") != "object") throw new FormatException("根节点必须是 JSON 对象。");
                    ReadGroup(root, "", translations, values, schema, propertyPaths, name!, singleton);
                } catch (Exception error) when (error is XmlException or FormatException) {
                    throw new FormatException($"{file.Path}: {error.Message}", error);
                }
            }

            if (!languages.TryGetValue(fallback, out var defaultTranslations))
                throw new FormatException($"未找到默认语言 '{fallback}'，请提供对应 JSON 文件或设置 DefaultLanguage。");
            foreach (var language in languages) {
                var missing = values.Keys.Where(key => !language.Value.ContainsKey(key)).ToArray();
                if (missing.Length > 0) output.ReportDiagnostic(Diagnostic.Create(Missing, location, language.Key,
                    missing.Length, string.Join(", ", missing.Take(3)), fallback));
            }
            var code = new StringBuilder("// <auto-generated/>\n");
            if (!symbol.ContainingNamespace.IsGlobalNamespace) code.Append("namespace ").Append(symbol.ContainingNamespace.ToDisplayString()).AppendLine(";");
            code.Append("public sealed class @").Append(name).AppendLine(" : global::Scaffold.Mvvm.Mvvm.LangBase, global::Scaffold.Mvvm.Mvvm.ILanguageSource {");
            if (name == "SupportedLanguages" || values.ContainsKey("SupportedLanguages"))
                throw new FormatException("SupportedLanguages 是生成类的保留名称。");
            code.Append("    public static global::System.Collections.Generic.IReadOnlyList<string> SupportedLanguages { get; } = global::System.Array.AsReadOnly(new string[] { ")
                .Append(string.Join(", ", languages.Keys.Select(key => SymbolDisplay.FormatLiteral(key, true)))).AppendLine(" });");
            code.Append(singleton ? "    private @" : "    public @").Append(name)
                .AppendLine("() => global::Scaffold.Mvvm.Mvvm.LangManager.Instance.Register(this);");
            if (singleton) {
                code.Append("    public static @").Append(name).AppendLine(" Instance { get; } = new();");
            }
            var apply = new StringBuilder("    void global::Scaffold.Mvvm.Mvvm.ILanguageSource.ApplyLanguage(string langKey) {\n");
            var index = 0;
            foreach (var entry in values) {
                var fallbackText = defaultTranslations.TryGetValue(entry.Key, out var text) ? text : entry.Key;
                string field;
                do { field = "__translation" + index++; } while (values.ContainsKey(field) || field == name);
                code.Append("    private string ").Append(field).Append(" = ").Append(SymbolDisplay.FormatLiteral(fallbackText, true)).AppendLine(";");
                code.Append("    public string @").Append(entry.Key).Append(" { get => ").Append(field)
                    .Append("; set => base.SetProperty(ref ").Append(field).AppendLine(", value); }");
                apply.Append("        this.@").Append(entry.Key).AppendLine(" = langKey switch {");
                foreach (var language in languages) {
                    var translation = language.Value.TryGetValue(entry.Key, out var localized) ? localized : fallbackText;
                    apply.Append("            ").Append(SymbolDisplay.FormatLiteral(language.Key, true)).Append(" => ")
                        .Append(SymbolDisplay.FormatLiteral(translation, true)).AppendLine(",");
                }
                apply.Append("            _ => ").Append(SymbolDisplay.FormatLiteral(fallbackText, true)).AppendLine(" };");
            }
            code.Append(apply.AppendLine("    }"));
            output.AddSource("LanguageDetection.g.cs", SourceText.From(code.AppendLine("}").ToString(), Encoding.UTF8));
        } catch (Exception error) when (error is FormatException or ArgumentException or IOException or NotSupportedException) {
            output.ReportDiagnostic(Diagnostic.Create(Invalid, location, error.Message));
        }
    }

    private static void ReadGroup(XElement group, string parent, Dictionary<string, string> translations,
        SortedDictionary<string, string> defaults, Dictionary<string, bool> schema,
        Dictionary<string, string> propertyPaths, string className, bool singleton) {
        var siblings = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in group.Elements()) {
            var key = (string?)entry.Attribute("item") ?? entry.Name.LocalName;
            var path = parent.Length == 0 ? key : parent + "." + key;
            if (!SyntaxFacts.IsValidIdentifier(key) || key.StartsWith("@", StringComparison.Ordinal) || !siblings.Add(key))
                throw new FormatException($"'{path}' 的键名无效或重复。");
            var type = (string?)entry.Attribute("type");
            var isGroup = type == "object";
            if (!isGroup && type != "string") throw new FormatException($"'{path}' 必须是对象或字符串。");
            if (schema.TryGetValue(path, out var previous) && previous != isGroup)
                throw new FormatException($"'{path}' 在不同语言中的结构不一致。");
            schema[path] = isGroup;
            if (isGroup) {
                ReadGroup(entry, path, translations, defaults, schema, propertyPaths, className, singleton);
                continue;
            }

            var property = path.Replace('.', '_');
            if (property == className || (singleton && property == "Instance"))
                throw new FormatException($"'{path}' 与生成类成员冲突。");
            if (propertyPaths.TryGetValue(property, out var other) && other != path)
                throw new FormatException($"'{path}' 和 '{other}' 会生成相同的属性 '{property}'。");
            propertyPaths[property] = path;
            if (!defaults.ContainsKey(property)) defaults.Add(property, entry.Value);
            translations.Add(property, entry.Value);
        }
    }
}