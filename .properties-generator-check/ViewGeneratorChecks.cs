using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Scaffold.DiProvider.Gen;

internal static class ViewGeneratorChecks {
    public static void Run() {
        var referencePaths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Concat(new[] {
                typeof(Scaffold.DiProvider.Attributes.IScaffoldDataContext).Assembly.Location,
                typeof(Microsoft.Extensions.DependencyInjection.IKeyedServiceProvider).Assembly.Location
            }).Distinct();
        var references = referencePaths.Select(path => MetadataReference.CreateFromFile(path)).ToArray();
        const string preamble = """
using System;
using Scaffold.DiProvider.Attributes;
using Microsoft.Extensions.DependencyInjection;
public class Control { public object? DataContext { get; set; } }
[Properties]
public sealed partial class Vm { public string Child => "child"; }
public class DerivedVm : ParentVm { }
[Properties]
public partial class ParentVm { public int Child => 123; }
public sealed class Provider : IServiceProvider, IKeyedServiceProvider {
    public object Value = new Vm();
    public object? LastKey;
    public object? GetService(Type type) => Value;
    public object? GetKeyedService(Type type, object? key) { LastKey = key; return Value; }
    public object GetRequiredKeyedService(Type type, object? key) { LastKey = key; return Value; }
}

""";
        var cases = new (string Name, string Source, string? Diagnostic)[] {
            ("ViewDirect", """
[ScaffoldView<Vm>] public partial class View : Control { }
public static class Probe {
    public static bool Verify() {
        var view = new View(); var provider = new Provider();
        ((IScaffoldDataContext)view).SetDataContext(provider);
        return ReferenceEquals(((IScaffoldDataContext)view).GetDataContext(), provider.Value);
    }
}
""", null),
            ("ViewKeyedProperty", """
[ScaffoldView<Vm>("vm-key", PropertyName = "Child")] public partial class View : Control { }
public static class Probe {
    public static bool Verify() {
        var view = new View(); var provider = new Provider();
        ((IScaffoldDataContext)view).SetDataContext(provider);
        return Equals(((IScaffoldDataContext)view).GetDataContext(), "child") && Equals(provider.LastKey, "vm-key");
    }
}
""", null),
            ("ViewInheritedProperties", """
[ScaffoldView<DerivedVm>(PropertyName = "Child")] public partial class View : Control { }
public static class Probe {
    public static bool Verify() {
        var view = new View(); var provider = new Provider { Value = new DerivedVm() };
        ((IScaffoldDataContext)view).SetDataContext(provider);
        return Equals(view.DataContext, 123);
    }
}
""", null),
            ("ViewManualProperties", """
public sealed class ManualVm : IProperties { public object? Properties(string name) => name; }
[ScaffoldView<ManualVm>(PropertyName = "Custom")] public partial class View : Control { }
public static class Probe {
    public static bool Verify() {
        var view = new View(); var provider = new Provider { Value = new ManualVm() };
        ((IScaffoldDataContext)view).SetDataContext(provider);
        return Equals(view.DataContext, "Custom");
    }
}
""", null),
            ("ViewEmptyProperty", "[ScaffoldView<Vm>(PropertyName = \"\")] public partial class View : Control { }", null),
            ("ViewNestedGeneric", "public partial class Outer<T> where T : class { [ScaffoldView<Vm>] public partial class View : Control { } }", null),
            ("ViewTypedDataContext", "[ScaffoldView<Vm>] public partial class View { public Vm? DataContext { get; set; } }", null),
            ("ViewMissingDataContext", "[ScaffoldView<Vm>] public partial class View { }", "SDI015"),
            ("ViewReadOnly", "[ScaffoldView<Vm>] public partial class View { public object? DataContext => null; }", "SDI015"),
            ("ViewWriteOnly", "[ScaffoldView<Vm>] public partial class View { public object? DataContext { set { } } }", "SDI015"),
            ("ViewInitOnly", "[ScaffoldView<Vm>] public partial class View { public object? DataContext { get; init; } }", "SDI015"),
            ("ViewPrivateBaseSetter", "public class Base { public object? DataContext { get; private set; } } [ScaffoldView<Vm>] public partial class View : Base { }", "SDI015"),
            ("ViewStaticDataContext", "[ScaffoldView<Vm>] public partial class View { public static object? DataContext { get; set; } }", "SDI015"),
            ("ViewHiddenDataContext", "[ScaffoldView<Vm>] public partial class View : Control { public new object? DataContext; }", "SDI015"),
            ("ViewNonPartial", "[ScaffoldView<Vm>] public class View : Control { }", "SDI014"),
            ("ViewMissingProperties", "public class PlainVm { } [ScaffoldView<PlainVm>(PropertyName = \"Child\")] public partial class View : Control { }", "SDI016"),
            ("ViewWrongDataContextType", "[ScaffoldView<Vm>] public partial class View { public int DataContext { get; set; } }", "SDI015"),
            ("ViewManualImplementation", """
[ScaffoldView<Vm>] public partial class View : Control, IScaffoldDataContext {
    public void SetDataContext(IServiceProvider serviceProvider) { DataContext = "manual"; }
}
public static class Probe {
    public static bool Verify() {
        IScaffoldDataContext view = new View();
        view.SetDataContext(new Provider());
        return Equals(view.GetDataContext(), "manual");
    }
}
""", null),
            ("ViewManualGetter", """
[ScaffoldView<Vm>] public partial class View : Control, IScaffoldDataContext {
    public object? GetDataContext() => "manual-getter";
}
public static class Probe {
    public static bool Verify() {
        var view = new View(); var provider = new Provider();
        ((IScaffoldDataContext)view).SetDataContext(provider);
        return ReferenceEquals(view.DataContext, provider.Value) && Equals(((IScaffoldDataContext)view).GetDataContext(), "manual-getter");
    }
}
""", null)
        };
        foreach (var test in cases) {
            var compilation = CSharpCompilation.Create(test.Name,
                new[] { CSharpSyntaxTree.ParseText(preamble + test.Source) }, references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            GeneratorDriver driver = CSharpGeneratorDriver.Create(
                new ScaffoldViewGenerator().AsSourceGenerator(), new PropertiesGenerator().AsSourceGenerator());
            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
            if (test.Diagnostic is not null && !diagnostics.Any(item => item.Id == test.Diagnostic)) {
                throw new Exception(test.Name + ": missing " + test.Diagnostic);
            }
            var errors = output.GetDiagnostics().Concat(diagnostics)
                .Where(item => item.Severity == DiagnosticSeverity.Error && item.Id != test.Diagnostic).ToArray();
            if (errors.Length > 0) {
                throw new Exception(test.Name + ": " + string.Join("\n", errors.Select(item => item.ToString())));
            }
            if (test.Source.Contains("bool Verify")) {
                using var stream = new MemoryStream();
                var result = output.Emit(stream);
                if (!result.Success) { throw new Exception(string.Join("\n", result.Diagnostics)); }
                var assembly = System.Reflection.Assembly.Load(stream.ToArray());
                if (!(bool)assembly.GetType("Probe")!.GetMethod("Verify")!.Invoke(null, null)!) {
                    throw new Exception(test.Name + ": runtime verification failed");
                }
            }
            Console.WriteLine("PASS " + test.Name);
        }
    }
}
