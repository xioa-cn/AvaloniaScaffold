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
    /// <summary>从页面所属容器解析 ViewModel，并应用生成的属性映射。</summary>
    /// <param name="serviceProvider">页面所在模块的服务容器；生成器在此容器中按 ViewModel 类型及可选服务键解析实例。</param>
    void SetDataContext(IServiceProvider serviceProvider);
    /// <summary>获取页面实际使用的数据上下文，包括 PropertyName 映射后的值。</summary>
    /// <returns>页面当前的数据上下文；尚未设置或属性映射结果为空时返回 null。</returns>
    object? GetDataContext();
}