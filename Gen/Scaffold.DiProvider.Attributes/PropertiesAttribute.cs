namespace Scaffold.DiProvider.Attributes;

[AttributeUsage(AttributeTargets.Class,AllowMultiple = false, Inherited = false)]
public class PropertiesAttribute : Attribute {
    
}

public interface IProperties {
    object? Properties(string propertyName);
}