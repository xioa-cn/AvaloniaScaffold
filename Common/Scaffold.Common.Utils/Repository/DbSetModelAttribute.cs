
namespace Scaffold.Common.Utils.Repository;

/// <summary>
/// 标记供生成器发现的实体类。它负责“选中哪种实体”；表名、列和索引仍由实体上的 SqlSugar 特性描述。
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class DbSetModelAttribute : Attribute {
    /// <summary>SqlSugar 上下文上的查询属性名；不指定时使用实体类名，不影响映射表名。</summary>
    public string? PropertyName { get; set; }
    /// <summary>默认参与生成；显式设为 false 会从生成清单中排除，不表示删除数据库中的旧表。</summary>
    public bool IsUsing { get; set; } = true;
}

public enum DbEntityEnum {
    DbSet,
    EntityBuilder,
    /// <summary>生成 SqlSugar 的泛型建表调用和仓储注册；这是授权库使用的模式。</summary>
    SqlSugarCodeFirst,
}

public interface IEntityTypeVisitor {
    void Visit<T>() where T : class, new();
}

/// <summary>
/// 标记需要生成辅助方法的 partial 上下文；SetType 限定实体所属的基类或接口，Entity 选择生成模式。
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class DbSetMapperAttribute : Attribute {
    public DbEntityEnum Entity { get; set; }

    public DbSetMapperAttribute(Type setType) {
        SetType = setType;
    }

    public Type SetType { get; set; }
}
