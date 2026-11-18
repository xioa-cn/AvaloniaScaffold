namespace Scaffold.DiProvider.Attributes;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class PropertiesSourceAttribute : Attribute {
}

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public class ExcludedPropertySourceAttribute : Attribute {
}

public interface IProperties {
    object? Properties(string propertyName);
}