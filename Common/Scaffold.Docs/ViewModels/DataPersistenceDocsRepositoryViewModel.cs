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
[Description("Repository：按实体查询与写入")]
[PageRouter<Control, DiDocsPage>(Target = "RepositoryDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DataPersistenceDocsRepositoryViewModel))]
public partial class DataPersistenceDocsRepositoryViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DataPersistenceDocsRepositoryViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DataPersistenceDocsRepositoryViewModel() { }

    public string PageTitle => "数据持久化文档";
    public string Breadcrumb => "开发文档  /  数据持久化  /  Repository";
    public string Title => "Repository：按实体查询与写入";
    public string Summary => "IRepository<TContext, T> 负责一个数据库中一种实体的访问：TContext 指定数据库上下文，T 指定实体。仓储决定读写哪些记录，工作单元决定何时把同一上下文的写入一起提交。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("仓储什么时候注册，业务代码注入什么？", "授权模块调用 AddAuthorizationMapperWithChildren，在父容器和模块子容器分别注册作用域服务。AddRepositories 注册具体上下文和 IUnitOfWork<TContext>，再用生成的 VisitEntityTypes 逐个调用 AddRepository。默认实现用 TryAddScoped 注册，不覆盖已登记的专用仓储。例如，授权模块先把等级实体的通用接口指向 IAuthorizationGradeRepository，因此同一作用域通过这两个接口取得的是同一个等级仓储。"),
        new("Query()：先组合条件，再执行查询", "返回 ISugarQueryable<T>，不是内存列表。可以继续添加 Where、OrderBy 或投影，到 ToListAsync 等终结方法才读取数据库。若只需判断存在或统计数量，不必先取回整张表。",
            "var rows = await grades.Query().Where(grade => grade.Level >= 10).OrderBy(grade => grade.Level).ToListAsync();"),
        new("FindAsync 与 FirstOrDefaultAsync：按主键还是按业务条件？", "FindAsync 按映射主键查一行。参数虽是 object[]，目前只接受一个非空键，不支持复合主键。授权等级的主键是 Id，不是业务字段 Level。FirstOrDefaultAsync 按表达式查一行；两者未找到都返回 null。条件可能匹配多行且顺序有意义时，改用 Query 显式排序。",
            "var byId = await grades.FindAsync([id], token);\nvar byLevel = await grades.FirstOrDefaultAsync(grade => grade.Level == level, token);"),
        new("AnyAsync 与 CountAsync：检查存在或统计条数", "AnyAsync 返回是否有匹配记录，CountAsync 返回匹配记录数；省略条件时分别判断表是否非空、统计全表。两者都查询数据库，不包含仅通过 Add 登记、尚未提交的记录。"),
        new("GetPageAsync：稳定排序后再翻页", "页码从 1 开始，每页允许 1 至 1000 条。方法先按 predicate 查总数，再对相同条件排序并执行 Skip/Take。请给出稳定排序，例如按唯一主键 Id；并发写入时，两次查询不保证是同一快照。PagedResult 的 Items 是当前页，TotalCount 是匹配总数，另有 PageNumber、PageSize、TotalPages 和 HasNextPage。超出末页时 Items 为空。",
            "var page = await grades.GetPageAsync(1, 20, query => query.OrderBy(grade => grade.Id),\n    grade => grade.Level >= 10, token);"),
        new("Add 与 AddRange：登记新增，提交时才校验", "Add 把插入操作放入上下文队列。提交时才验证 Required、MaxLength 等约束并执行 INSERT，自增主键回填到原对象。AddRange 先枚举整个集合、检查是否含 null，再逐项调用 Add；它不是单条批量 SQL，也不复制实体。登记后若又修改对象，写入的是执行时的值。"),
        new("Update：先读完整实体，再登记更新", "Repository 继承 SqlSugar 的 SimpleClient<T>，延迟提交的 Update 是 IRepository 的显式接口实现。用接口调用，不要把具体客户端的同名方法当成排队写入。它按主键更新实体，并不跟踪哪些属性发生变化；只填 Id 和一个字段就更新，可能覆盖其他列。下面的仓储和工作单元来自同一作用域。",
            """
            using var scope = provider.CreateScope();
            var grades = scope.ServiceProvider.GetRequiredService<IRepository<AuthorizationDbContext, AuthorizationGrade>>();
            var work = scope.ServiceProvider.GetRequiredService<IUnitOfWork<AuthorizationDbContext>>();
            var grade = await grades.FindAsync([id], token);
            if (grade is null) return;
            grade.Name = "设备操作员";
            grades.Update(grade);
            await work.SaveChangesAsync(token);
            """),
        new("Remove 与 RemoveRange：登记按主键删除", "Remove 登记单条删除，RemoveRange 先固定集合并排除 null，再逐条登记删除。两者均须由同一作用域的工作单元提交。若业务要求“只允许删除没有用户引用的等级”，应调用专用等级仓储的 DeleteUnusedAsync：它用带 NOT EXISTS 条件的 SQL 立即执行，不等 SaveChangesAsync，也不等同于通用 Remove。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
