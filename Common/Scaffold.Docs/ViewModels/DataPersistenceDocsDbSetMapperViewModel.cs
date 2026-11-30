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
[Description("DbSetMapper 与 DbSetModel：从实体生成查询入口")]
[PageRouter<Control, DiDocsPage>(Target = "DbSetMapperDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DataPersistenceDocsDbSetMapperViewModel))]
public partial class DataPersistenceDocsDbSetMapperViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DataPersistenceDocsDbSetMapperViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DataPersistenceDocsDbSetMapperViewModel() { }

    public string PageTitle => "数据持久化文档";
    public string Breadcrumb => "开发文档  /  数据持久化  /  DbSetMapper 与 DbSetModel";
    public string Title => "DbSetMapper 与 DbSetModel：从实体生成查询入口";
    public string Summary => "授权库里的 db.Users 不是手写的，也不代表数据库有一张叫 Users 的表。DbSetMapper 在上下文上指定要收哪些实体；DbSetModel 在实体上表示参与生成。两边匹配，编译器才为上下文补出查询入口。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("DbSetMapper：给上下文划定实体范围", "构造参数 setType 设置 SetType，可以指定实体基类或接口。授权库传入 AuthorizationMapperBase，并显式选择 SqlSugarCodeFirst；因此不仅要给实体加标记，它还必须继承这个基类。SqlSugar 模式的上下文必须是继承 AppDbContext 的非静态 partial class；如果它是嵌套类型，外层也必须是非 file 的 partial 类型。下面是授权上下文声明上的完整特性。",
            "[DbSetMapper(typeof(AuthorizationMapperBase), Entity = DbEntityEnum.SqlSugarCodeFirst)]"),
        new("DbSetModel：标记实体，命名查询属性", "AuthorizationUser 继承 AuthorizationMapperBase，并在自身声明 DbSetModel(PropertyName = \"Users\")；因此代码通过 db.Users 查询，而 SugarTable 指定的实际表名仍是 AuthorizationUser。PropertyName 省略时用实体类名。IsUsing 默认是 true；设为 false 只会把该实体排除在生成清单之外，不会删除旧表或旧数据。这两个特性都只能用于类、不能重复，也不从基类继承。",
            """
            [DbSetModel(PropertyName = "Users")]
            [SugarTable("AuthorizationUser", "授权用户账户表")]
            public class AuthorizationUser : AuthorizationMapperBase
            """),
        new("Entity：三种模式分别生成什么？", "DbSet 是省略 Entity 时的默认模式：为 EF Core 上下文生成以实体类名命名的 DbSet<T> 属性。EntityBuilder 也面向 EF Core，生成实现 IEntityBuilder 的方法，逐个调用 modelBuilder.Entity<T>()。SqlSugarCodeFirst 才是本项目授权库采用的模式，生成 ISugarQueryable<T> 查询属性、InitializeTables() 和 VisitEntityTypes()。不要在 SqlSugar 上下文上省略 Entity。"),
        new("编译时生成，运行时才访问数据库", "授权模块把 Scaffold.Authorization.Gen 作为 Analyzer 引用。DbSetGenerator 在当前编译及引用程序集中查找启用 DbSetModel 的类，再按上下文的 SetType 筛选。以用户实体为例，以下三行分别出现在生成的查询属性、InitializeTables 和 VisitEntityTypes 中。生成器本身不会打开数据库。",
            """
            public ISugarQueryable<AuthorizationUser> Users => Database.Queryable<AuthorizationUser>();

            Database.CodeFirst.InitTables<AuthorizationUser>();

            visitor.Visit<AuthorizationUser>();
            """),
        new("生成清单怎样接到建表、仓储和 AOT？", "运行时，EnsureSqliteSchema 调用 InitializeTables 才执行建表逻辑；AddRepositories 则把 VisitEntityTypes 交给注册器，按具体实体注册仓储。生成的 InitializeTables 还为每个入选实体声明 DynamicDependency，以便 AOT 保留实体成员。这不替代启动项目对 SQLite 驱动类型的保留配置；新增实体也不等于已升级现有数据库。"),
        new("找不到新属性时，按什么顺序查？", "先看实体是否直接标记 DbSetModel、IsUsing 是否为 true、是否匹配 SetType，以及上下文项目是否引用生成器。若编译器报 SDB001，查上下文基类和 partial 声明；SDB002 查 SetType、模式及所需接口；SDB003 查实体可见性、是否为封闭的非抽象类，以及 SqlSugar 模式要求的公开无参构造函数；SDB004 查 PropertyName 是否为合法且唯一的标识符、是否与上下文成员或生成方法重名。改查询属性名用 PropertyName，改物理表名则看 SugarTable 和数据库升级步骤。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
