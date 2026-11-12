namespace Scaffold.DiProvider.Attributes;

[AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false)]
public class ModuleNameAttribute : Attribute {
    public string ModuleName { get; set; }

    public ModuleNameAttribute(string moduleName) {
        ArgumentNullException.ThrowIfNull(moduleName);
        ModuleName = moduleName;
    }
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public class UsingAutoModuleAttribute : Attribute {
}