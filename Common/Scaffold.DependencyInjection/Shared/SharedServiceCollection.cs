namespace Scaffold.DependencyInjection.Shared;

public class RegisterInfo {
    public Type Type { get; set; }

    public string? Keyed { get; set; }

    public RegisterInfo(Type type, string? keyed = null) {
        Type = type;
        Keyed = keyed;
    }
}

/// <summary>
/// 容器共享服务 父容器构建前添加有效 如果子模块中有共享类 可以在模块Module类中使用static构造来进行共享类注册
/// </summary>
public class SharedServiceCollection {
    
    public static SharedServiceCollection? Instance { get; private set; }
    
    private List<RegisterInfo> _sharedRegisterInfo;
    
    public SharedServiceCollection() {
        _sharedRegisterInfo = new List<RegisterInfo>();
    }

    public void Register(RegisterInfo registerInfo) {
        _sharedRegisterInfo.Add(registerInfo);
    }
    
    public IReadOnlyList<RegisterInfo> RegisterInfos() {
        return _sharedRegisterInfo;
    }
}