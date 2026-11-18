# SqlSugar 仓储：从实体到一次提交

## 1. 新增一张表，要在哪里写代码？

以授权库为例：实体继承 `AuthorizationMapperBase` 并标记 `[DbSetModel]`，生成器才会为它生成仓储注册和建表调用。`[DbSetModel]` 回答“选哪些实体”；`[SugarTable]`、`[SugarColumn]`、`[SugarIndex]` 回答“表、列、索引是什么样”。例如用户的 `Id` 是自增主键，`Account` 有唯一索引，而 `Name` 是显示名，不要求唯一。

这三个时间点不要混淆：

1. **编译时**：生成器为上下文补上查询属性、`VisitEntityTypes` 和 `InitializeTables`。`context.Users` 每次返回新的 SqlSugar 查询，不持有仓储。仓储继承 `SimpleClient<T>`，业务通过 DI 注入 `IRepository<TContext,T>` 保留延迟写入语义。
2. **注册服务时**：`AddAuthorizationMapper` 注册作用域上下文、工作单元和每种实体的仓储。注册不等于建表。
3. **启动初始化时**：`EnsureSqliteSchema()` 开事务，调用生成的 `InitializeTables()`，由 SqlSugar 根据实体映射处理实际数据库结构。更改已有表的列名、类型或约束时，先备份并用旧库副本验证，不要把 Code First 当作数据迁移脚本。

## 2. 一次新增和查询

以下代码放在已有 `IServiceScopeFactory scopeFactory` 的异步方法内；假设授权表已初始化，等级 `7` 尚未定义。

```csharp
await using var scope = scopeFactory.CreateAsyncScope();
var services = scope.ServiceProvider;
var grades = services.GetRequiredService<IRepository<AuthorizationDbContext, AuthorizationGrade>>();
var work = services.GetRequiredService<IUnitOfWork<AuthorizationDbContext>>();

var grade = new AuthorizationGrade { Level = 7, Name = "审核员" };
grades.Add(grade);                  // 只登记，还没有 INSERT，也还没有新主键。
await work.SaveChangesAsync();      // 现在才验证、写入、回填 grade.Id 并提交事务。
var saved = await grades.FindAsync([grade.Id]); // 按主键 Id 查，不是按业务等级 Level 查。
```

读取不需要提交。判断等级是否已定义用 `await grades.AnyAsync(g => g.Level == 7)`；读取一页用 `await grades.GetPageAsync(1, 20, q => q.OrderBy(g => g.Id))`。分页会发送两次查询：一次统计总数，一次读取当前页。先在数据库排序再分页，不必先加载整张表。

## 3. 为什么修改属性后还要 Update？

仓储没有自动变更跟踪。读取完整实体后修改属性，再调用 `Update` 登记，最后调用同一作用域的 `SaveChangesAsync`。`Update` 不是“只更新刚改过的列”；不要只构造一个带主键和新值的空对象，否则其他属性也可能被覆盖。`Remove` 同样只登记，`AddRange` / `RemoveRange` 是逐条登记，不是批量 SQL。

## 4. 事务和异常在哪里发生？

同一作用域、同一上下文下的仓储共享待写队列，工作单元按登记顺序执行。`[Required]`、`[MaxLength]` 在执行新增或更新委托时验证；重复账号等唯一索引冲突由数据库在写入时报告。因此异常处理应覆盖 `SaveChangesAsync`，不能只包住 `Add`。一旦进入事务执行阶段，失败会回滚并清空队列；重试应重新读取和登记。释放作用域不会自动提交。

取消令牌在发出查询前、分页两次查询之间、提交事务的各个写操作之间等位置检查，不保证中止一条已经执行中的 SQL。不要并发使用同一上下文，也不要把作用域里的仓储保存到单例中。
