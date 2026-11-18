namespace Scaffold.DependencyInjection.Attributes;

[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public class InjectKeyAttribute : Attribute {
    public InjectKeyAttribute(string key) {
        Key = key;
    }

    public string Key { get; set; }
}