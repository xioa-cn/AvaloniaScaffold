namespace Scaffold.DependencyInjection.Attributes;

[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public class ContainerFromAttributes : Attribute {
    public ContainerFromAttributes(string containerName) {
        ContainerName = containerName;
    }

    public string ContainerName { get; set; }
}