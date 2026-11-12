namespace Scaffold.DiProvider.Attributes;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class ScaffoldViewAttribute<TDataContext> : Attribute {
    public Type DataContextType { get; }
    
    public string? Keyed { get; }

    public string? PropertyName { get; set; }

    public ScaffoldViewAttribute(string? keyed  = null) {
        Keyed = keyed;
        DataContextType = typeof(TDataContext);
    }
}

public interface IScaffoldDataContext {
    void SetDataContext(IServiceProvider serviceProvider);
}