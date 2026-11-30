using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service]
[Description("AppDbContext：从登记写入到事务提交")]
[PageRouter<Control, DiDocsPage>(Target = "AppDbContextDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DataPersistenceDocsAppDbContextViewModel))]
public partial class DataPersistenceDocsAppDbContextViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DataPersistenceDocsAppDbContextViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DataPersistenceDocsAppDbContextViewModel() { }

    public string PageTitle => "数据持久化文档";
    public string Breadcrumb => "开发文档  /  数据持久化  /  AppDbContext";
    public string Title => "AppDbContext：从登记写入到事务提交";
    public string Summary => "AppDbContext 持有一个 SqlSugarClient 和一组待执行的写操作。它不跟踪实体：查出一条记录、修改属性，再调用 SaveChangesAsync，并不会自动生成 UPDATE。要通过仓储更新，先调用 Update 登记变更。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("构造函数：谁创建上下文？", "AppDbContext(ConnectionConfig config) 是受保护的构造函数。授权模块注册的是具体类型 AuthorizationDbContext，由它传入 SQLite 连接配置。基类先设置 StaticConfig.EnableAot = true，再创建 SqlSugarClient；它不负责建表。请在一个业务作用域内解析上下文和仓储：同一作用域的用户和等级仓储共用队列，不同作用域的提交彼此独立。"),
        new("Database：直接执行，不进待写队列", "只读属性 Database 返回当前 SqlSugarClient。用 Queryable 构造查询，调用 ToListAsync 等方法时读取数据库，不会顺便提交待写操作。通过 Database.Ado.ExecuteCommandAsync 执行的 SQL 也不进队列；在 SaveChangesAsync 之前已经独立执行的命令，不会因随后那次提交失败而回滚。"),
        new("Enqueue：仓储登记的是操作，不是实体快照", "Enqueue(Func<Task<int>> operation) 是程序集内部方法。业务代码调用仓储的 Add、Update 或 Remove；仓储把实际写入封装成委托，依次放入上下文。Add 后实体还没有写入，验证和自增主键回填发生在执行插入时。如果在提交前再次修改同一个对象，委托会读到修改后的值。"),
        new("一次更新：查询、登记、提交", "以下示例假定授权库已初始化。找到等级后，改 Name 只影响内存对象；通过仓储接口调用 Update 才登记更新。最后必须在同一作用域提交，换一个作用域得到的是另一个上下文。",
            """
            using var scope = provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AuthorizationDbContext>();
            var grades = scope.ServiceProvider.GetRequiredService<IAuthorizationGradeRepository>();
            var grade = await grades.FirstOrDefaultAsync(g => g.Level == 10, cancellationToken);
            if (grade is null) return;

            grade.Name = "设备操作员";
            grades.Update(grade);
            await db.SaveChangesAsync(cancellationToken);
            """),
        new("SaveChangesAsync：什么时候开始事务，返回什么？", "入口先检查 CancellationToken。未取消且队列为空时返回 0，不开事务。否则调用 BeginTranAsync，按登记顺序逐条等待写操作，全部成功后调用 CommitTranAsync。返回的 int 是每条操作返回值之和，不是排队的委托数量。同一个上下文不要并发登记或并发提交。"),
        new("取消或失败后：队列还在吗？", "如果传入的令牌已经取消，方法会在打开事务前抛出取消异常，队列保留；BeginTranAsync 本身失败也尚未进入清理队列的代码。事务开始后，方法在每条操作前和提交前再次检查令牌，但不会中断已发出的 SQL。此阶段若取消或写入失败，会尝试回滚、向调用方抛出异常，并清空队列。此时只重调 SaveChangesAsync 不会重放写入；应重新读取数据库状态，再决定要登记哪些操作。"),
        new("Dispose：释放不等于保存", "Dispose() 释放当前 SqlSugarClient，不执行待写操作。由 DI 管理时让作用域负责释放；需要持久化的修改必须在离开作用域前显式等待 SaveChangesAsync。不要把上下文保存到单例或带到已经结束的作用域之外使用。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
