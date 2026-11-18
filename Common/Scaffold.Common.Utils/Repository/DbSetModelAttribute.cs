using Microsoft.EntityFrameworkCore;

namespace Scaffold.Common.Utils.Repository;

/// <summary>
/// 类识别为 DbSet 特性
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class DbSetModelAttribute : Attribute {
    public bool IsUsing { get; set; } = true;
}

public enum DbEntityEnum {
    DbSet,
    EntityBuilder,
}

/// <summary>
/// DbContext 自动生成DbSet特性
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public class DbSetMapperAttribute : Attribute {
    public DbEntityEnum Entity { get; set; }

    public DbSetMapperAttribute(Type setType) {
        SetType = setType;
    }

    public Type SetType { get; set; }
}

public interface IEntityBuilder {
    void EntityBuilder(ModelBuilder modelBuilder);
}