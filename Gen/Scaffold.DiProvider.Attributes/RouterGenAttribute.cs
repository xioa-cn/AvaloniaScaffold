namespace Scaffold.DiProvider.Attributes;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public class RouterGenAttribute : Attribute {
    public string ModuleRouter { get; set; }
    
    public Type RouterProviderType { get; set; }

    public RouterGenAttribute(Type routerProviderType,string moduleRouter) {
        ModuleRouter = moduleRouter;
        RouterProviderType = routerProviderType;
    }
}