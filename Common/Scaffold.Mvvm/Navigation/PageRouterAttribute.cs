using System.Diagnostics.CodeAnalysis;

namespace Scaffold.Mvvm.Navigation;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class PageRouterAttribute<TService,
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)]
    TImplementation> : Attribute {
    public string Target { get; set; }
    public string ContainerName { get; set; }
    public string ServiceKey { get; set; }
    public string? ViewModelKey { get; set; }
}

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public class RouteRegisterAttribute : Attribute {
    public Type RegisterType { get; set; } = typeof(INavigationService);
    public string RegisterMethod { get; set; } = "NavigateRegister";
}