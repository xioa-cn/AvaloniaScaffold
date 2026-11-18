# DbSet 映射生成器

在使用 `[DbSetMapper(typeof(BaseEntity))]` 的项目中以 Analyzer 引用本项目：

```xml
<ProjectReference Include="路径/Scaffold.Authorization.Gen.csproj"
                  OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
```

目标必须继承 EF Core `DbContext`，目标和外层类型必须为 `partial`。
扫描当前编译及引用程序集，选取直接或间接继承 `SetType`（或实现该接口）、
直接标记 `[DbSetModel]` 且未设置 `IsUsing = false` 的类。默认 `IsUsing = true`。
支持通过命名属性覆盖 `SetType`，支持开放泛型基类匹配，但实体本身必须为封闭类型。

`Entity = DbEntityEnum.DbSet`（默认）生成与实体同名的属性：

```csharp
public DbSet<AuthorizationGrade> AuthorizationGrade => base.Set<AuthorizationGrade>();
```

`Entity = DbEntityEnum.EntityBuilder` 则为目标添加 `IEntityBuilder` 接口和方法：

```csharp
public void EntityBuilder(ModelBuilder modelBuilder)
{
    if (modelBuilder is null) throw new ArgumentNullException(nameof(modelBuilder));
    modelBuilder.Entity<AuthorizationGrade>();
}
```

EntityBuilder 模式不额外生成 DbSet，也不覆盖 OnModelCreating；在已有
`OnModelCreating` 中调用 `EntityBuilder(modelBuilder)`，或由基础 DbContext 调用接口。
不会自动创建数据库或执行迁移。

诊断：SDB001 为目标或 partial 声明无效，SDB002 为配置无效，
SDB003 为实体不可访问或包含泛型参数，SDB004 为生成成员与已有成员或其他实体重名。
生成文件采用短类型名加稳定哈希，代码统一四空格缩进。
