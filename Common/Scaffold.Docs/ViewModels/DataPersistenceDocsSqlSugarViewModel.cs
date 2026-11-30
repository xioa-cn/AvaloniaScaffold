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
[Description("SqlSugar：授权库与 Native AOT")]
[PageRouter<Control, DiDocsPage>(Target = "SqlSugarDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DataPersistenceDocsSqlSugarViewModel))]
public partial class DataPersistenceDocsSqlSugarViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DataPersistenceDocsSqlSugarViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DataPersistenceDocsSqlSugarViewModel() { }

    public string PageTitle => "数据持久化文档";
    public string Breadcrumb => "开发文档  /  数据持久化  /  SqlSugar";
    public string Title => "SqlSugar：授权库与 Native AOT";
    public string Summary => "项目用 SqlSugar 把用户、权限等级和按钮权限写入 SQLite。下面以一条权限等级记录为例，从连接配置讲到建表、查询和事务提交，再说明发布为本机程序时需要保留哪些类型。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("连接从哪里来？", "Scaffold.Common.Package 引用 SqlSugarCore 5.1.4.221。ScaffoldStartup/appSettings.json 的 Authorization:ConnectionString 指定数据库；默认相对路径以进程工作目录为准。若发布后看起来像丢了数据，先核对实际打开的文件。Program.Main 先调用 AddAuthorizationSetting()，再将配置工厂传给 AddAuthorizationMapperWithChildren。注册不会打开数据库或建表。",
            """
            .AddAuthorizationMapperWithChildren(sp =>
                sp.GetRequiredService<IOptions<AuthorizationSetting>>().Value)
            """),
        new("谁持有 SqlSugarClient？", "授权服务在父容器和各模块子容器中分别注册，不共享全局客户端。同一作用域的仓储共用 AuthorizationDbContext 和待提交队列。首次创建上下文时才读取连接字符串（默认 Data Source=authorization.db）；缺失或空白会报错。上下文用 DbType.Sqlite、InitKeyType.Attribute 和 IsAutoCloseConnection=true 构造客户端：从特性读取主键，让客户端管理连接开关。释放作用域不等于提交事务。"),
        new("一条权限等级如何映射到表？", "AuthorizationGrade 继承 AuthorizationMapperBase，继承的 Id 由 SugarColumn 指定为自增主键。SugarTable 指定物理表名，SugarIndex 为业务字段 Level 建唯一索引；用户通过 Level 关联等级，不是通过 Id。DbSetModel 是项目生成器识别实体的标记，不是 SqlSugar 的表映射。下面是现有实体声明的节选。",
            """
            [DbSetModel(PropertyName = "Grades")]
            [SugarIndex("IX_AuthorizationGrade_Level", nameof(Level), OrderByType.Asc, true)]
            [SugarTable("AuthorizationGrade", "权限等级定义表")]
            public class AuthorizationGrade : AuthorizationMapperBase
            """),
        new("什么时候建表，旧库会自动迁移吗？", "AuthorizationDbContext 的 DbSetMapper 指定实体基类和 SqlSugarCodeFirst 模式。Scaffold.Authorization.Gen 在编译时生成 Grades 等查询属性、InitializeTables() 和 VisitEntityTypes()。等级仓储的 EnsureSchemaReady() 检查等级表和用户表；只要有一张缺失，就调用 EnsureSqliteSchema()，在同一事务内对实体执行 InitTables<T>()、执行按钮权限表 DDL 并写入结构说明。两张表都存在时该检查直接跳过，因此新增实体或改列不能指望旧库下次启动就升级；应在旧库副本上验证升级步骤。"),
        new("读写示例：Add 之后为什么还查不到？", "以下是针对空测试库的例子，假定上下文和等级仓储来自同一作用域。Add 只登记写操作；SaveChangesAsync 才校验实体、执行插入、回填 Id 并提交。查询属性返回 ISugarQueryable<T>，调用 ToListAsync 才读取结果。仓储的 Update、Remove 同样需要提交；直接通过 Database.Ado 执行的 SQL 不经过这个队列。",
            """
            using var scope = provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AuthorizationDbContext>();
            var grades = scope.ServiceProvider.GetRequiredService<IAuthorizationGradeRepository>();
            grades.EnsureSchemaReady();
            grades.Add(new AuthorizationGrade { Level = 10, Name = "操作员" });
            await db.SaveChangesAsync();
            var rows = await db.Grades.Where(g => g.Level == 10).ToListAsync();
            """),
        new("事务失败后如何处理？", "AppDbContext.SaveChangesAsync 对空队列返回 0；否则开启事务，依次执行本作用域登记的写操作，全部成功才提交。进入事务执行阶段后，失败会回滚，队列也会清空。例如 Level 违反唯一索引后，只重调 SaveChangesAsync 不会重试原操作：应重新读取、纠正数据，再登记并提交。不要并发使用同一个上下文。"),
        new("AOT 第一步：在创建客户端前启用 SqlSugar 的 AOT 模式", "开关在 Common/Scaffold.Common.Utils/Repository/Infrastructure/AppDbContext.cs，而不在页面或仓储里。所有派生上下文都会先打开 SqlSugar 的静态开关，再创建客户端。它控制库的运行方式，不负责把宿主编译为本机程序，也不能代替保留反射元数据。",
            "StaticConfig.EnableAot = true;\nDatabase = new SqlSugarClient(config);"),
        new("AOT 第二步：保留业务实体和 SQLite 驱动", "业务实体由生成器处理：它在 InitializeTables() 上为每个匹配实体生成 DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(实体))，并直接生成 InitTables<实体>()。驱动由启动项目的 ScaffoldStartup/SqlSugar.rd.xml 处理：在 SqlSugar 程序集下逐项保留 SQLite Provider、Code First、查询与增删改构造器，以及表和列的描述类型。不要把业务实体清单和驱动清单混为一谈；更换数据库或升级驱动时，应复核后者。以下仅为文件节选。",
            """
            <Assembly Name="SqlSugar">
              <Type Name="SqlSugar.SqliteCodeFirst" Dynamic="Required All" />
              <Type Name="SqlSugar.SqliteProvider" Dynamic="Required All" />
              <Type Name="SqlSugar.SqliteQueryable`1" Dynamic="Required All" />
            </Assembly>
            """, "XML"),
        new("AOT 第三步：由启动项目发布", "ScaffoldStartup.csproj 启用 PublishAot，并通过 RdXmlFile 把反射指令交给本机编译器。仅复制 XML 到输出目录不是同一件事，也不需要给每个业务模块都加 PublishAot。下面是启动项目的关键配置。",
            """
            <PropertyGroup>
              <PublishAot>true</PublishAot>
            </PropertyGroup>
            <ItemGroup>
              <RdXmlFile Include="SqlSugar.rd.xml" />
            </ItemGroup>
            """, "XML"),
        new("怎样验证发布结果？", "从仓库根目录发布启动项目。以下以 Windows x64 为例。用发布目录中的可执行文件运行，把连接字符串指向独立测试库：先验证空库建表，再通过权限等级功能新增、查询、修改和删除未被引用的等级。若仅发布版失败，按失败点检查：新实体是否进入生成的 InitializeTables，报错的 SqlSugar 驱动类型是否被宿主的 rd.xml 保留。普通 Debug 构建不能代替这一步。",
            "dotnet publish ScaffoldStartup/ScaffoldStartup.csproj -c Release -r win-x64", "Shell")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}