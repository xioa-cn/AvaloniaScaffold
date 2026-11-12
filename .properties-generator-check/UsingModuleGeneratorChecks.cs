using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Scaffold.DiProvider.Gen;

internal static class UsingModuleGeneratorChecks {
    public static void Run() {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => !Path.GetFileName(path).StartsWith("Scaffold.", StringComparison.Ordinal))
            .Select(path => MetadataReference.CreateFromFile(path));
        const string source = """
using System;
using System.Collections.Generic;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.Mvvm.Module;
namespace Scaffold.DiProvider.Attributes {
    public class UsingAutoModuleAttribute : Attribute { }
    public class ModuleNameAttribute(string name) : Attribute { }
}
namespace Scaffold.DiProvider.Gen {
    public class SingletonModuleAttribute : Attribute { }
}
namespace Scaffold.Mvvm.Module {
    public abstract class ScaffoldModule { }
    public class ProjectModule {
        public Dictionary<string, ScaffoldModule> Modules { get; private set; } = new();
        public void LocatorModule(Dictionary<string, ScaffoldModule> modules) { Modules = modules; }
    }
    public static class ServiceExtensions {
        public static IServiceCollection AddProjectModule(this IServiceCollection services, Action<ProjectModule>? action = null) {
            var module = new ProjectModule();
            action?.Invoke(module);
            services.AddSingleton(module);
            return services;
        }
    }
}
namespace Example {
    [Scaffold.DiProvider.Attributes.UsingAutoModule]
    public class Entry { }
    [Scaffold.DiProvider.Attributes.ModuleName("Example")]
    [Scaffold.DiProvider.Gen.SingletonModule]
    public partial class ExampleModule : Scaffold.Mvvm.Module.ScaffoldModule {
        public static ExampleModule Instance { get; } = new();
    }
    public static class Probe {
        public static bool Verify() {
            var services = new ServiceCollection();
            var returned = services.AddProjectModule(ModuleCollection.AddLocatorModules);
            if (!ReferenceEquals(services, returned) || services.Count != 1) return false;
            var registered = (Scaffold.Mvvm.Module.ProjectModule)services[0].ImplementationInstance!;
            if (!ReferenceEquals(registered.Modules["Example"], ExampleModule.Instance)) return false;
            Action<Scaffold.Mvvm.Module.ProjectModule> action = ModuleCollection.AddLocatorModules;
            var independent = new Scaffold.Mvvm.Module.ProjectModule();
            action(independent);
            if (!ReferenceEquals(independent.Modules["Example"], ExampleModule.Instance)) return false;
            try { ModuleCollection.AddLocatorModules(null!); return false; }
            catch (ArgumentNullException) { return true; }
        }
    }
}
""";
        var compilation = CSharpCompilation.Create("LocatorChecks", new[] { CSharpSyntaxTree.ParseText(source) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new UsingModuleGenerator().AsSourceGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        var errors = output.GetDiagnostics().Concat(diagnostics).Where(item => item.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length > 0) { throw new Exception(string.Join("\n", errors.Select(item => item.ToString()))); }
        var generated = driver.GetRunResult().GeneratedTrees.Single().ToString();
        if (generated.Contains("IServiceCollection") || generated.Contains("IServiceProvider") || generated.Contains("AddProjectModule")) {
            throw new Exception("Locator action still depends on the service container");
        }
        using var stream = new MemoryStream();
        var result = output.Emit(stream);
        if (!result.Success) { throw new Exception(string.Join("\n", result.Diagnostics)); }
        var assembly = System.Reflection.Assembly.Load(stream.ToArray());
        if (!(bool)assembly.GetType("Example.Probe")!.GetMethod("Verify")!.Invoke(null, null)!) {
            throw new Exception("Locator registration callback or service collection mismatch");
        }
        Console.WriteLine("PASS LocatorActionPassedToAddProjectModule");
    }
}
