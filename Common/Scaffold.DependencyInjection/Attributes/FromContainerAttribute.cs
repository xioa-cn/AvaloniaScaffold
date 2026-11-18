namespace Scaffold.DependencyInjection.Attributes;

[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public class FromContainerAttribute : Attribute {
    public FromContainerAttribute(string containerName = "") {
        ContainerName = containerName;
    }

    public string ContainerName { get; set; }
}