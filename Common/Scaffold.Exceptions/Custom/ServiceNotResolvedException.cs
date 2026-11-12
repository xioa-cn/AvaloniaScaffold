namespace Scaffold.Exceptions.Custom;

/// <summary>
/// 服务未在DI容器中注册、未构建
/// </summary>
public class ServiceNotResolvedException : InvalidOperationException
{
    public Type ServiceType { get; }

    public ServiceNotResolvedException(Type serviceType)
        : base($"指定服务 {serviceType.FullName} 没有被构建进容器，未完成注册。")
    {
        ServiceType = serviceType;
    }

    public ServiceNotResolvedException(Type serviceType, string? message)
        : base(message)
    {
        ServiceType = serviceType;
    }

    public ServiceNotResolvedException(Type serviceType, string? message, Exception? innerException)
        : base(message, innerException)
    {
        ServiceType = serviceType;
    }
}