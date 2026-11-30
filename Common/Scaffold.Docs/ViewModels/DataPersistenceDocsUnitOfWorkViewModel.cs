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
[Description("UnitOfWork 与 Repository：多个仓储一次提交")]
[PageRouter<Control, DiDocsPage>(Target = "UnitOfWorkDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DataPersistenceDocsUnitOfWorkViewModel))]
public partial class DataPersistenceDocsUnitOfWorkViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DataPersistenceDocsUnitOfWorkViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DataPersistenceDocsUnitOfWorkViewModel() { }

    public string PageTitle => "数据持久化文档";
    public string Breadcrumb => "开发文档  /  数据持久化  /  UnitOfWork 与 Repository";
    public string Title => "UnitOfWork 与 Repository：多个仓储一次提交";
    public string Summary => "如果“创建等级并分配给用户”必须同时成功，就不要在创建等级后先保存。让两个仓储各自登记写入，等业务操作准备完毕，再由一个工作单元提交。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("三者各管什么？", "Repository 负责某种实体的查询和写入登记；AppDbContext 持有 SqlSugarClient 和待写队列；UnitOfWork 只暴露统一提交的入口。UnitOfWork<TContext> 的构造函数接收已有上下文，不创建、释放上下文，也没有自己的队列。SaveChangesAsync(token) 原样转交给该上下文，所以不需要先调工作单元保存，再调上下文保存。"),
        new("怎样确保两个仓储参加同一次提交？", "AddRepositories<TContext> 把具体上下文和 IUnitOfWork<TContext> 注册为 Scoped。仓储和工作单元都从当前作用域解析 TContext：同一个作用域、同一种上下文，才共享待写队列。不要在每个仓储方法中另建作用域，也不要用另一个容器中的工作单元替当前仓储提交。相同的 SQLite 连接字符串并不代表同一个事务。"),
        new("示例：新增等级，并更新一个已有用户", "假设授权库已初始化，userId 是已有用户的主键，newLevel 是尚未使用的业务等级值。先查用户，避免找不到人时仍登记新增；然后用等级仓储和用户仓储分别登记变更。用户引用的是等级的 Level，而不是自增 Id，因此不需要为了取得主键而中途提交。",
            """
            using var scope = provider.CreateScope();
            var services = scope.ServiceProvider;
            var grades = services.GetRequiredService<IRepository<AuthorizationDbContext, AuthorizationGrade>>();
            var users = services.GetRequiredService<IRepository<AuthorizationDbContext, AuthorizationUser>>();
            var work = services.GetRequiredService<IUnitOfWork<AuthorizationDbContext>>();

            var user = await users.FindAsync([userId], token);
            if (user is null) return;

            grades.Add(new AuthorizationGrade { Level = newLevel, Name = "设备操作员" });
            user.Level = newLevel;
            users.Update(user);
            await work.SaveChangesAsync(token);
            """),
        new("一次提交和分两次提交有什么区别？", "一次提交会在同一事务中先插入等级，再更新用户；后一条写入抛出异常时，前一条插入也会回滚。若在 grades.Add 之后先保存，等级已经单独提交，第二次保存失败也撤不回它。SaveChangesAsync 返回各条操作结果之和，不是业务成功标志：例如更新影响 0 行本身不等于抛出异常，不能仅凭事务提交断言用户一定更新成功。"),
        new("取消或失败之后还能直接重试吗？", "如果调用时令牌已经取消，事务尚未开始，待写队列保留。事务开始后，执行失败或检查到取消会尝试回滚并清空队列；再次保存空队列返回 0，不会重放刚才的命令。回滚的是数据库，不会自动恢复内存中的 user.Level。此时应重新读取用户和等级，确认业务条件后再登记写入。"),
        new("哪些操作不在这次提交里？", "工作单元只提交这个上下文排队的操作。查询不会触发保存；直接执行 Database.Ado 命令的专用方法（例如等级仓储的 DeleteUnusedAsync）也不会排到下一次保存。另一个数据库的工作单元有独立事务，先后 await 两个工作单元不构成跨库原子提交。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
