namespace Scaffold.DependencyInjection.Attributes;

[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public class QualifierAttributes : Attribute {
    public QualifierAttributes(string serviceName) {
        ServiceName = serviceName;
    }

    public string ServiceName { get; set; }
}