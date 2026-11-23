namespace Scaffold.DiProvider.Attributes;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class ModuleNameAttribute : Attribute {
    public string ModuleName { get; set; }
    
    public string? GeneratorClassName { get; set; }

    public ModuleNameAttribute(string moduleName) {
        ArgumentNullException.ThrowIfNull(moduleName);
        ModuleName = moduleName;
    }
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class UsingAutoModuleAttribute : Attribute {
}