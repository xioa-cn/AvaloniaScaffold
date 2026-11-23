namespace Scaffold.DependencyInjection.Attributes;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class DependencyGraphAttribute : Attribute {
    public string RelativePath { get; set; } = "./DependencyGraph.md";
}