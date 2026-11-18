namespace Scaffold.DependencyInjection.Attributes;

[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public class InjectAttribute : Attribute {
    public bool Lazy { get; set; }
}

[AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
public class InjectionConstructorAttribute : Attribute {
}

[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
public class FromConstructorPropertyAttribute : Attribute {
}

[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public class FromConstructorFieldAttribute : Attribute {
}

public interface IAutomaticGeneration {
    void ConstructionInitialization();
}