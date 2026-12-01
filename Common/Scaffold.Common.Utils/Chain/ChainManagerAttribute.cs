using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Common.Utils.Chain;

/// <summary>
/// 任务管理者特性
/// </summary>
/// <param name="chainEnumType"></param>
/// <typeparam name="T"></typeparam>
/// <typeparam name="TEnum"></typeparam>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class ChainManagerAttribute(Type chainEnumType, Type responsibilityType)
    : Attribute {
    /// <summary>
    /// 链条 遵循 枚举类型
    /// </summary>
    public Type ChainEnumType { get; } = chainEnumType;

    /// <summary>
    /// 执行者类型基类
    /// </summary>
    public Type ResponsibilityType { get; set; } = responsibilityType;
}

[AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
public class ChainConstructorAttribute : Attribute {
    public Type ServiceType { get; set; }

    public ServiceLifetime ServiceLifetime { get; set; } = ServiceLifetime.Transient;

    public string? ServiceKeyed { get; set; }
}