# 页面按钮权限生成器

页面项目以 Analyzer 引用本项目（写法见下节）。给顶层 `partial` 页面加 `[AuthorizationScaffoldPage("RoutePage")]`，在 AXAML 中为参与授权的操作控件设置稳定的 `x:Name`。生成代码直接引用 Avalonia 的命名字段，不反射，也不遍历控件树；模板实例、匿名按钮不列入集合。

页面不需要注入权限仓储、调用初始化方法或订阅事件。生成器实现 `INavigationButtonAuthorization`；区域导航在激活新建或复用的页面前检查此接口，只有受管页面才解析仓储并准备权限。读取权限期间默认禁用受管控件，随后仅解除允许项的限制，不覆盖原有绑定。账号变化和本进程通过仓储修改规则后自动重新检查。直接 `new` 页面并自行展示不经过区域导航，不会触发这个入口。

在服务作用域内解析 `IButtonPermissionRepository`，例如 `await repo.SetAllowedLevelsAsync("RoutePage", "SaveButton", [1, 3]);`。仅精确匹配的等级可操作；空数组禁止所有人，`null` 删除规则（恢复不限等级）。路由标识和控件名是数据库主键的一部分，重命名时需迁移旧规则。此功能只控制 UI，敏感命令和业务操作仍需独立鉴权。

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
