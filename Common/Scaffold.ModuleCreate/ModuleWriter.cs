using System.Xml.Linq;

namespace Scaffold.ModuleCreate;

internal static class ModuleWriter {
    internal static string DefaultClassName(string name) => name.Replace(".", "");

    internal static string? IdentifierError(string label, string value, bool allowDots = false) {
        if (string.IsNullOrWhiteSpace(value)) return label + "不能为空。";
        if (allowDots && value.Contains('.'))
            return value.Split('.').Any(segment => IdentifierError(label, segment) != null)
                ? label + "的每一段都必须是有效名称，例如 Scaffold.Docs。" : null;
        if (!char.IsLetter(value[0]) || char.IsLower(value[0]) || !value.All(ch => char.IsLetterOrDigit(ch) || ch == '_'))
            return label + "必须以大写字母或中文等无大小写字母开头，且只包含字母、数字或下划线。";
        return null;
    }

    public static string Create(string root, string folder, string name, string type) {
        if ((IdentifierError("模块名", name, allowDots: true) ?? IdentifierError("模块类名", type)) is { } reason) throw new ArgumentException(reason);
        if (string.IsNullOrWhiteSpace(folder) || Path.IsPathRooted(folder)) throw new ArgumentException("请输入项目相对文件夹。");
        var target = Path.GetFullPath(folder, root);
        var relative = Path.GetRelativePath(root, target);
        if (relative == "." || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar) || Path.IsPathRooted(relative))
            throw new ArgumentException("项目文件夹必须位于解决方案目录内。");
        for (var part = new DirectoryInfo(target); part != null && part.FullName != root; part = part.Parent) {
            if (part.LinkTarget != null) throw new IOException("项目文件夹路径不能经过符号链接。");
        }
        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any()) throw new IOException($"目录“{relative}”非空，未写入文件。请选择空目录或新的子目录，例如 {Path.Combine(relative, name)}。");

        var references = new XElement("ItemGroup");
        void Reference(string path, bool analyzer = false) {
            if (!File.Exists(path)) throw new FileNotFoundException("缺少基础项目：" + path);
            var include = Path.GetRelativePath(target, path).Replace('/', '\\');
            var item = new XElement("ProjectReference", new XAttribute("Include", include));
            if (analyzer) item.Add(new XAttribute("OutputItemType", "Analyzer"), new XAttribute("ReferenceOutputAssembly", "false"));
            references.Add(item);
        }
        foreach (var project in new[] { "Scaffold.DependencyInjection", "Scaffold.Mvvm", "Scaffold.Common.Utils" })
            Reference(Path.Combine(root, "Common", project, project + ".csproj"));
        var gen = Path.Combine(root, "Gen");
        Reference(Path.Combine(gen, "Scaffold.DiProvider.Attributes", "Scaffold.DiProvider.Attributes.csproj"));
        foreach (var dir in Directory.GetDirectories(gen, "*.Gen").Order(StringComparer.Ordinal))
            Reference(Path.Combine(dir, Path.GetFileName(dir) + ".csproj"), true);

        var projectFile = new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"),
            new XElement("PropertyGroup", new XElement("TargetFramework", "net10.0"), new XElement("ImplicitUsings", "enable"),
                new XElement("Nullable", "enable"), new XElement("RootNamespace", "Scaffold.Modules." + name)), references,
            new XElement("ItemGroup", new XElement("CompilerVisibleProperty", new XAttribute("Include", "MSBuildProjectDirectory")),
                new XElement("AdditionalFiles", new XAttribute("Include", @"Locales\*.json"))));
        var existing = Directory.Exists(target);
        var staging = Path.Combine(Path.GetDirectoryName(target)!, ".scaffold-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        void Write(string path, string content) {
            using var writer = new StreamWriter(new FileStream(Path.Combine(staging, path), FileMode.CreateNew, FileAccess.Write));
            writer.WriteLine(content);
        }
        var moved = new Stack<string>();
        try {
            Directory.CreateDirectory(Path.Combine(staging, "Locales"));
            Write(name + ".csproj", projectFile.ToString());
            Write(type + ".cs", ModuleTemplates.Module(name, type));
            Write(type + ".Icon.cs", ModuleTemplates.Icon(name, type));
            Write("DependencyGraph.md", "# Dependency Graph");
            Write(Path.Combine("Locales", "zh_cn.json"), $$"""{ "Title": "{{name}} 模块" }""");
            Write(Path.Combine("Locales", "en_us.json"), $$"""{ "Title": "{{name}} module" }""");
            if (!existing) Directory.Move(staging, target);
            else {
                foreach (var file in Directory.GetFiles(staging)) {
                    var destination = Path.Combine(target, Path.GetFileName(file));
                    File.Move(file, destination);
                    moved.Push(destination);
                }
                Directory.Move(Path.Combine(staging, "Locales"), Path.Combine(target, "Locales"));
            }
        } catch {
            foreach (var file in moved) File.Delete(file);
            throw;
        } finally {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        }
        return Path.Combine(target, name + ".csproj");
    }
}
