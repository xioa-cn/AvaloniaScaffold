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
[Description("创建自己的 DbContext 和数据表")]
[PageRouter<Control, DiDocsPage>(Target = "CreateDbContextDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DataPersistenceDocsCreateDbContextViewModel))]
public partial class DataPersistenceDocsCreateDbContextViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DataPersistenceDocsCreateDbContextViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DataPersistenceDocsCreateDbContextViewModel() { }

    public string PageTitle => "数据持久化文档";
    public string Breadcrumb => "开发文档  /  数据持久化  /  创建自己的 DbContext 和数据表";
    public string Title => "创建自己的 DbContext 和数据表";
    public string Summary => "以设备清单为例：创建独立的 DeviceDbContext，在 devices.db 中建立 Device 表，最后写入并读回一台设备。示例沿用授权库的 SqlSugar Code First 方式，不修改 authorization.db。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("1. 给业务模块引用生成器", "假设模块位于 Common/DeviceModule。在声明 DeviceDbContext 的项目中确认以下引用已存在，不要重复添加。Scaffold.Common.Utils 提供上下文、仓储和特性；Scaffold.Authorization.Gen 虽然名字中有 Authorization，也能为自定义上下文生成代码。它必须作为 Analyzer 引用。",
            """
            <ItemGroup>
              <ProjectReference Include="..\Scaffold.Common.Utils\Scaffold.Common.Utils.csproj" />
              <ProjectReference Include="..\..\Gen\Scaffold.Authorization.Gen\Scaffold.Authorization.Gen.csproj"
                                OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
            </ItemGroup>
            """, "XML"),
        new("2. 定义设备实体和物理表名", "在模块中新增 Device.cs。DeviceEntity 是本库的标记基类，用来与授权实体区分。SugarTable 指定 SQLite 表名 Device；DbSetModel 的 PropertyName 只决定 C# 查询入口叫 Devices。Id 标为自增主键，插入时不必手动赋值。",
            """
            using Scaffold.Common.Utils.Repository;
            using SqlSugar;

            namespace DeviceModule;

            public abstract class DeviceEntity { }

            [DbSetModel(PropertyName = "Devices")]
            [SugarTable("Device")]
            public class Device : DeviceEntity {
                [SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
                public int Id { get; set; }
                public string Name { get; set; } = string.Empty;
            }
            """),
        new("3. 创建上下文", "在同一模块新增 DeviceDbContext.cs。必须写 partial 并指定 SqlSugarCodeFirst。编译后应能使用 Devices、InitializeTables() 和 VisitEntityTypes()；它们由生成器提供，不要再手写一份。此时还没有执行建表 SQL。",
            """
            using Scaffold.Common.Utils.Repository;
            using Scaffold.Common.Utils.Repository.Infrastructure;
            using SqlSugar;

            namespace DeviceModule;

            [DbSetMapper(typeof(DeviceEntity), Entity = DbEntityEnum.SqlSugarCodeFirst)]
            public sealed partial class DeviceDbContext(string connectionString)
                : AppDbContext(new ConnectionConfig {
                    ConnectionString = connectionString,
                    DbType = DbType.Sqlite,
                    InitKeyType = InitKeyType.Attribute,
                    IsAutoCloseConnection = true
                });
            """),
        new("4. 在使用设备库的容器注册服务", "在模块的 RegisterTypes(IServiceCollection servicesCollection) 中调用下面的扩展方法，导入 Scaffold.Common.Utils.Repository。第一项提供上下文工厂；第二项逐个登记本库实体的仓储。注册后，同一作用域可解析 DeviceDbContext、IRepository<DeviceDbContext, Device> 和 IUnitOfWork<DeviceDbContext>。相对文件名以进程工作目录为准；部署时可换成配置中的可写绝对路径。",
            """
            servicesCollection.AddRepositories<DeviceDbContext>(
                _ => new DeviceDbContext("Data Source=devices.db"),
                DeviceDbContext.VisitEntityTypes);
            """),
        new("5. 在空测试库建表，写入并读回", "将下面的方法放在 DeviceModule 命名空间内的类中，从注册过设备库的模块容器传入 provider。InitializeTables 才真正创建表；Add 只是登记写入，SaveChangesAsync 成功后才会回填 Id。按这个 Id 查询，应读回刚插入的“温度采集器”。这是首次验证流程，不要在每次保存设备时都建表。",
            """
            // using Microsoft.Extensions.DependencyInjection;
            // using Scaffold.Common.Utils.Repository.Domain;
            public static async Task<string> VerifyDeviceStoreAsync(IServiceProvider provider) {
                using var scope = provider.CreateScope();
                var services = scope.ServiceProvider;
                var db = services.GetRequiredService<DeviceDbContext>();
                db.InitializeTables();

                var devices = services.GetRequiredService<IRepository<DeviceDbContext, Device>>();
                var work = services.GetRequiredService<IUnitOfWork<DeviceDbContext>>();
                var device = new Device { Name = "温度采集器" };
                devices.Add(device);
                await work.SaveChangesAsync();
                var saved = await devices.FindAsync([device.Id]);
                return saved?.Name ?? throw new InvalidOperationException("未读回刚插入的设备");
            }
            """),
        new("已有上下文，只想再加一张表？", "无需再创建 DbContext 或重复调用 AddRepositories。让新实体继承 DeviceEntity，直接标记 DbSetModel 并选择未使用的查询属性名，用 SugarTable 指定物理表名，重新编译。先在旧库副本上验证建表或升级步骤，再部署；仅编译和注册不会更新已有数据库。若编译时没有 Devices，检查 Analyzer 引用、partial 和实体基类；若运行时报找不到表，先核对连接实际指向的文件，以及是否执行了结构初始化。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
