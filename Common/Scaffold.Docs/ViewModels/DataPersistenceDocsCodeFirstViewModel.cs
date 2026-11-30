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
[Description("Code First：执行时机与旧库加表")]
[PageRouter<Control, DiDocsPage>(Target = "CodeFirstDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DataPersistenceDocsCodeFirstViewModel))]
public partial class DataPersistenceDocsCodeFirstViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DataPersistenceDocsCodeFirstViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DataPersistenceDocsCodeFirstViewModel() { }

    public string PageTitle => "数据持久化文档";
    public string Breadcrumb => "开发文档  /  数据持久化  /  Code First";
    public string Title => "Code First：什么时候执行，旧数据库怎么加表？";
    public string Summary => "特性决定哪些实体参与建表；真正改变数据库的是运行时调用。编译项目、注册仓储、解析 DbContext，甚至调用 SaveChangesAsync，都不会替自定义模块执行 InitializeTables()。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("应该在哪个时机执行？", "在连接字符串已确定、能解析目标上下文之后，在第一条依赖新结构的查询或写入之前执行。新库可以由模块在启动时统一初始化，也可以把检查放在首次业务访问入口。已有用户数据的库，把结构变更放在受控的版本升级步骤中，成功后再开放业务；不要在每次保存、每个页面构造函数里反复建表。"),
        new("现有案例：登录时为何不必手动建表？", "以 AuthorizationUserService.SignInAsync 为例：账号和密码通过非空检查后，它先调用 grades.EnsureSchemaReady()，再查询用户。注册用户和等级服务的相关入口也做同样的检查。AuthorizationGradeRepository 首次检查时，只要等级表或用户表有一张不存在，就调用 EnsureSqliteSchema()。检查成功后设置的是当前仓储实例的 _schemaReady，不是数据库版本号，也不是每次应用启动都会重建库。",
            """
            if (_schemaReady) return;
            if (!context.Database.DbMaintenance.IsAnyTable(nameof(AuthorizationGrade), false) ||
                !context.Database.DbMaintenance.IsAnyTable(nameof(AuthorizationUser), false))
                context.EnsureSqliteSchema();
            _schemaReady = true;
            """),
        new("是谁真正执行了 Code First？", "EnsureSqliteSchema() 开启事务并调用 context.InitializeTables()。后者由生成器在编译时写好，运行时才逐个调用 Database.CodeFirst.InitTables<T>()。授权库还在同一事务内执行按钮权限表的建表 SQL、创建结构说明表并写入说明；成功提交，异常回滚。因此调用现有登录服务的人不用再写建表代码，但直接使用上下文或通用仓储会绕过这个业务入口。"),
        new("自己的设备库：使用者需要调用吗？", "模块作者需要安排一个显式入口；调用已封装业务服务的页面则不需要自己调用 Code First。下面示例适用于上一篇 DeviceDbContext 的首次初始化：在模块容器构建完成后、设备服务开始读写前调用一次。InitializeTables 会处理该上下文的全部入选实体，不是只处理本次新加的表。",
            """
            static void InitializeDeviceStore(IServiceProvider moduleProvider) {
                using var scope = moduleProvider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<DeviceDbContext>();
                db.InitializeTables();
            }
            """),
        new("旧库加表示例：保留 Device，新增 DeviceInspection", "不要删除 devices.db。先在设备模块定义新实体，继承 DeviceEntity 并标记 DbSetModel，让它进入 DeviceDbContext 的生成清单。这里 Inspections 是生成的 C# 查询属性名，DeviceInspection 才是下一步需要检查的物理表名。重新编译只更新代码，此刻旧库仍然只有原来的表。",
            """
            [DbSetModel(PropertyName = "Inspections")]
            [SugarTable("DeviceInspection")]
            public class DeviceInspection : DeviceEntity {
                [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
                public int Id { get; set; }
                public int DeviceId { get; set; }
            }
            """),
        new("在访问 Inspections 前执行升级", "本次只需增加一张表，可以在串行的模块升级入口中执行下面的代码，目标是同一个旧库文件。已有 Device 表不会被这次定向建表处理。不要把补表代码放进“仅当 Device 不存在”的分支：已安装的用户永远不会进入该分支。授权库同理，如果只新增第三个实体，而用户表和等级表都已存在，现有 EnsureSchemaReady() 会跳过初始化；需要另设升级步骤或调整检查条件。",
            """
            using var scope = moduleProvider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<DeviceDbContext>();
            if (!db.Database.DbMaintenance.IsAnyTable("DeviceInspection", false)) {
                db.Database.CodeFirst.InitTables<DeviceInspection>();
            }
            """),
        new("发布前怎么验证？", "先备份数据库，在包含真实旧结构的副本上记录 Device 的条数和一条已知记录，再运行升级。确认旧记录仍可读取、db.Inspections 可以查询，再运行一次确认不重复建表。也要用空库验证首次初始化能建齐两张表。检查表存在只适用于这个单纯加表的例子；改列名、补历史数据或调整约束时，应编写并验证有版本的迁移步骤，不能用“表存在”推断升级已完成。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
