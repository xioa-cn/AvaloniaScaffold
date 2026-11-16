namespace Scaffold.Authorization.AutoGen;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class AuthorizationScaffoldPageAttribute : Attribute {
    public string RouteName { get; set; }

    public AuthorizationScaffoldPageAttribute(string routeName) {
        this.RouteName = routeName;
    }
}