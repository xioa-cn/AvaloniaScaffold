# EF Core 仓储

## 组成

- `IRepository<TContext, T>` / `Repository<TContext, T>`：按数据库区分的查询、主键查找、增删改、显式排序分页。
- `IUnitOfWork<TContext>` / `UnitOfWork<TContext>`：只保存指定上下文中所有仓储的变更。
- `AppDbContext`：业务上下文基类，不绑定数据库类型或主键类型。
- `PagedResult<T>`：分页数据、总数和总页数。
- `AddRepositories<TContext>`：注册 Scoped 上下文、仓储与工作单元。

这里是基于 EF Core 的薄封装，不刻意隐藏 EF 查询能力；复杂查询可以继续使用
`Include`、`Select`、`AsSplitQuery`、`ToListAsync` 等扩展。

## 1. 定义实体和上下文

```csharp
using Microsoft.EntityFrameworkCore;
using Scaffold.Common.Utils.Repository.Infrastructure;

public sealed class Product {
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public sealed class ProductDbContext(DbContextOptions<ProductDbContext> options)
    : AppDbContext(options) {
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Product>().HasKey(product => product.Id);
        modelBuilder.Entity<Product>().Property(product => product.Name).HasMaxLength(200).IsRequired();
    }
}
```

实体需要通过 `DbSet`、`modelBuilder.Entity<T>()` 或显式配置加入模型。
仅请求 `IRepository<TContext, T>` 不会自动扫描和注册实体。

## 2. 注册到 MSDI

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Utils.Repository;

services.AddRepositories<ProductDbContext>(options =>
    options.UseSqlite("Data Source=products.db"));
```

连接字符串及数据库文件位置由应用决定。此方法不建库、不自动执行迁移。
业务项目应维护 EF 迁移，并在受控初始化步骤中执行 `Database.MigrateAsync()`。
不要将 `EnsureCreated` 和 migrations 混用。

一个服务集合可注册多个不同类型的业务上下文；同一上下文类型禁止重复注册。
派生上下文的构造函数应接收 `DbContextOptions<具体上下文类型>`，避免混用数据库配置。
独立模块容器可各自注册其上下文，但**不要**
通过 `SharedServiceCollection` 共享上下文或仓储实例。

## 3. 在桌面业务操作中创建作用域

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.Common.Utils.Repository.Domain;

public sealed class ProductService(IServiceScopeFactory scopeFactory) {
    public async Task<int> CreateAsync(string name, CancellationToken cancellationToken = default) {
        await using var scope = scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IRepository<ProductDbContext, Product>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork<ProductDbContext>>();

        var product = new Product { Name = name };
        repository.Add(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return product.Id;
    }

    public async Task<PagedResult<Product>> SearchAsync(string name, int pageNumber,
        CancellationToken cancellationToken = default) {
        await using var scope = scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IRepository<ProductDbContext, Product>>();
        return await repository.GetPageAsync(pageNumber, 20,
            query => query.OrderBy(product => product.Name).ThenBy(product => product.Id),
            product => product.Name.Contains(name), cancellationToken);
    }

    public async Task RenameAsync(int id, string name, CancellationToken cancellationToken = default) {
        await using var scope = scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IRepository<ProductDbContext, Product>>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork<ProductDbContext>>();

        var product = await repository.FindAsync([id], cancellationToken)
            ?? throw new InvalidOperationException("产品不存在。");
        product.Name = name;
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
```

同一个作用域内，相同 TContext 的仓储与工作单元共用同一上下文，不同 TContext 互相隔离。
可登记同一数据库中多个仓储的变更后提交一次。
不要从根容器解析后长期持有仓储，也不要对同一作用域的仓储使用 `Task.WhenAll` 并发查询。
需要并发时，为每个独立操作创建各自的作用域。

## 多库使用

例如另行定义继承 `AppDbContext` 的 `ArchiveDbContext`，也将 `Product` 加入其模型：

```csharp
services.AddRepositories<ProductDbContext>(options =>
    options.UseSqlite("Data Source=products.db"));
services.AddRepositories<ArchiveDbContext>(options =>
    options.UseSqlite("Data Source=archive.db"));

await using var scope = serviceProvider.CreateAsyncScope();
var products = scope.ServiceProvider.GetRequiredService<IRepository<ProductDbContext, Product>>();
var archive = scope.ServiceProvider.GetRequiredService<IRepository<ArchiveDbContext, Product>>();
var productWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork<ProductDbContext>>();
var archiveWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork<ArchiveDbContext>>();

products.Add(new Product { Name = "业务库商品" });
archive.Add(new Product { Name = "归档库商品" });
await productWork.SaveChangesAsync();
await archiveWork.SaveChangesAsync();
```

两个工作单元分别提交，第二个失败不会回滚第一个；此封装不提供跨库原子事务。
同一上下文类型连接多个数据库的动态路由不在本次范围内，应使用不同上下文类型区分。

## 查询与写入约定

- `Query()`、`FirstOrDefaultAsync()`、分页默认不跟踪；`Query(true)` 显式启用跟踪。
- `FindAsync([id])` 返回跟踪实体；复合主键按模型顺序传入，例如 `FindAsync([tenantId, code])`。
- `FindAsync` 会优先命中本地跟踪对象，不能用它代替租户或权限条件过滤。
- `Add`、`AddRange`、`Update`、`Remove`、`RemoveRange` 都不会自动保存。
- `Update` 遵循 EF 实体图更新规则，可能覆盖全部可写属性；部分字段更新优先使用跟踪对象。
- `Remove` 是物理删除；软删除、审计字段、租户条件和并发标记需要由具体业务模型定义。
- `Query().Include(...).Select(...).ToListAsync(token)` 必须在作用域释放前执行完成。
- 分页从第 1 页开始，每页最多 1000 条；必须显式排序，建议以唯一主键作为最终排序键。
- 总数与分页是两个顺序查询，并非自动一致快照；对一致性有要求时由业务层配置事务。
- 数据库异常、取消异常及 `DbUpdateConcurrencyException` 会向上传递，不会被转换成成功结果。

## 事务、迁移与发布

单次 `SaveChangesAsync` 使用数据库提供程序支持的默认事务行为。跨多次保存时，
可解析具体上下文并使用 `Database.BeginTransactionAsync`，业务层负责提交或回滚。

本仓储不在构造函数里建库，不默认开启敏感数据日志，不扫描程序集来隐式加载映射。
业务实体配置与 migrations 应放在业务项目中。

当前启动项目启用了 `PublishAot`。本仓储暴露动态 LINQ 查询，不承诺支持 NativeAOT 发布；
普通 JIT 构建通过不代表 AOT 发布可用。使用此仓储时应先采用常规 .NET 发布，或单独评估
EF 的编译模型、查询预编译以及所用数据库提供程序的 AOT 限制。
