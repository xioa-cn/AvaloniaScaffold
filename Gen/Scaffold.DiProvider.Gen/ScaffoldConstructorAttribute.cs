using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.DiProvider.Gen;

/// <summary>
/// 通过此构造函数注入容器
/// </summary>
[AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false)]
public class ScaffoldConstructorAttribute : Attribute {
    public ScaffoldConstructorAttribute() {
    }

    public ServiceLifetime ServiceLifetime { get; set; } = ServiceLifetime.Transient;
 

    public string? ServiceKeyed { get; set; }
}