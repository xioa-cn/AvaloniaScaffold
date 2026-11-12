using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Scaffold.DiProvider.Gen;

var contract = """
namespace Scaffold.DiProvider.Attributes {
    [System.AttributeUsage(System.AttributeTargets.Class)]
    public class PropertiesAttribute : System.Attribute { }
    public interface IProperties { object? Properties(string propertyName); }
}
""";
var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
    .Select(path => MetadataReference.CreateFromFile(path));
var cases = new (string Name, string Source, string? Diagnostic)[] {
    ("Access", """
public class Parent { public int Inherited => 12; protected string Protected => "base"; private int Hidden => 99; }
[Scaffold.DiProvider.Attributes.Properties]
public partial class Sample : Parent {
    public int Number => 42;
    private string Secret => "secret";
    public static int Static => 7;
    public string? Empty => null;
    public string @event => "keyword";
    public int this[int index] => index;
    public int WriteOnly { set { } }
}
public static class Probe {
    public static bool Verify() {
        var value = (Scaffold.DiProvider.Attributes.IProperties)new Sample();
        return Equals(value.Properties("Number"), 42) && Equals(value.Properties("Secret"), "secret")
            && Equals(value.Properties("Inherited"), 12) && Equals(value.Properties("Protected"), "base")
            && Equals(value.Properties("Static"), 7) && Equals(value.Properties("event"), "keyword")
            && value.Properties("Empty") is null && value.Properties("Hidden") is null
            && value.Properties("missing") is null && value.Properties("WriteOnly") is null;
    }
}
""", null),
    ("NestedGeneric", """
public partial class Outer<T> where T : class {
    [Scaffold.DiProvider.Attributes.Properties]
    public partial class Inner<TValue> where TValue : struct { public TValue Value { get; set; } }
}
""", null),
    ("Record", "[Scaffold.DiProvider.Attributes.Properties] public partial record Data(int Value);", null),
    ("NonPartial", "[Scaffold.DiProvider.Attributes.Properties] public class Data { }", "SDI011"),
    ("NonPartialOuter", "public class Outer { [Scaffold.DiProvider.Attributes.Properties] public partial class Data { } }", "SDI011"),
    ("Static", "[Scaffold.DiProvider.Attributes.Properties] public static partial class Data { }", "SDI012"),
    ("RefLike", "[Scaffold.DiProvider.Attributes.Properties] public partial class Data { public System.Span<int> Value => default; }", "SDI013"),
    ("ExistingImplementation", """
[Scaffold.DiProvider.Attributes.Properties]
public partial class Data : Scaffold.DiProvider.Attributes.IProperties {
    public object? Properties(string name) => name;
}
""", null),
    ("Unannotated", "public class Data { }", null)
};
foreach (var test in cases) {
    var compilation = CSharpCompilation.Create("Check" + test.Name,
        new[] { CSharpSyntaxTree.ParseText(contract + test.Source) }, references,
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    GeneratorDriver driver = CSharpGeneratorDriver.Create(new PropertiesGenerator().AsSourceGenerator());
    driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
    if (test.Diagnostic is not null && !diagnostics.Any(item => item.Id == test.Diagnostic)) {
        throw new Exception(test.Name + ": missing " + test.Diagnostic);
    }
    var errors = output.GetDiagnostics().Concat(diagnostics)
        .Where(item => item.Severity == DiagnosticSeverity.Error && item.Id != test.Diagnostic).ToArray();
    if (errors.Length > 0) { throw new Exception(test.Name + ": " + string.Join("\n", errors.Select(item => item.ToString()))); }
    if (test.Name == "Access") {
        using var stream = new MemoryStream();
        var result = output.Emit(stream);
        if (!result.Success) { throw new Exception(string.Join("\n", result.Diagnostics)); }
        var assembly = System.Reflection.Assembly.Load(stream.ToArray());
        if (!(bool)assembly.GetType("Probe")!.GetMethod("Verify")!.Invoke(null, null)!) { throw new Exception("Access failed"); }
    }
    Console.WriteLine("PASS " + test.Name);
}

var attributeTree = CSharpSyntaxTree.ParseText(contract);
var modelTree = CSharpSyntaxTree.ParseText("""
[Scaffold.DiProvider.Attributes.Properties]
public partial class Model { }
""", path: "Model.cs");
var incrementalCompilation = CSharpCompilation.Create("IncrementalCheck", new[] { attributeTree, modelTree }, references,
    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
GeneratorDriver incrementalDriver = CSharpGeneratorDriver.Create(new PropertiesGenerator().AsSourceGenerator());
foreach (var property in new[] { "", "public int First => 1;", "public int Second => 2;", "" }) {
    var updatedTree = CSharpSyntaxTree.ParseText("[Scaffold.DiProvider.Attributes.Properties] public partial class Model { " + property + " }", path: "Model.cs");
    incrementalCompilation = incrementalCompilation.ReplaceSyntaxTree(modelTree, updatedTree);
    modelTree = updatedTree;
    incrementalDriver = incrementalDriver.RunGeneratorsAndUpdateCompilation(incrementalCompilation, out var output, out var diagnostics);
    var generated = incrementalDriver.GetRunResult().GeneratedTrees.Single().ToString();
    if (generated.Contains("case \"First\"") != property.Contains("First") ||
        generated.Contains("case \"Second\"") != property.Contains("Second") ||
        output.GetDiagnostics().Concat(diagnostics).Any(item => item.Severity == DiagnosticSeverity.Error)) {
        throw new Exception("Incremental update failed: " + generated);
    }
}
Console.WriteLine("PASS IncrementalAddRenameRemove");

incrementalDriver = incrementalDriver.RunGeneratorsAndUpdateCompilation(incrementalCompilation, out var generatedCompilation, out _);
var editedTree = CSharpSyntaxTree.ParseText("[Scaffold.DiProvider.Attributes.Properties] public partial class Model { public int AddedLater => 3; }", path: "Model.cs");
generatedCompilation = generatedCompilation.ReplaceSyntaxTree(modelTree, editedTree);
incrementalDriver = incrementalDriver.RunGeneratorsAndUpdateCompilation(generatedCompilation, out _, out _);
if (!incrementalDriver.GetRunResult().GeneratedTrees.SingleOrDefault()?.ToString().Contains("case \"AddedLater\"") ?? true) {
    throw new Exception("Previously generated implementation suppressed regeneration");
}
Console.WriteLine("PASS PreviousGeneratedImplementation");

var partialTree = CSharpSyntaxTree.ParseText("public partial class Model { public int OtherFile => 4; }", path: "Model.Other.cs");
incrementalCompilation = incrementalCompilation.AddSyntaxTrees(partialTree);
incrementalDriver = incrementalDriver.RunGeneratorsAndUpdateCompilation(incrementalCompilation, out var partialOutput, out var partialDiagnostics);
if (!incrementalDriver.GetRunResult().GeneratedTrees.Single().ToString().Contains("case \"OtherFile\"") ||
    partialOutput.GetDiagnostics().Concat(partialDiagnostics).Any(item => item.Severity == DiagnosticSeverity.Error)) {
    throw new Exception("Partial declaration update failed");
}
Console.WriteLine("PASS SeparatePartialFile");
ViewGeneratorChecks.Run();
SharedRegionChecks.Run();
ModuleInitializationChecks.Run();
UsingModuleGeneratorChecks.Run();
NavigationRegionChecks.Run();
NavigationModelHostChecks.Run();
