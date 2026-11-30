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
[Description("创建自己的 Repository")]
[PageRouter<Control, DiDocsPage>(Target = "CreateRepositoryDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DataPersistenceDocsCreateRepositoryViewModel))]
public partial class DataPersistenceDocsCreateRepositoryViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DataPersistenceDocsCreateRepositoryViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DataPersistenceDocsCreateRepositoryViewModel() { }

    public string PageTitle => "数据持久化文档";
    public string Breadcrumb => "开发文档  /  数据持久化  /  创建自己的 Repository";
    public string Title => "创建自己的 Repository：为设备增加按名称查询";
    public string Summary => "如果只需要按主键查询和增删改，上一篇注册的 IRepository<DeviceDbContext, Device> 已经够用。本篇给设备增加一个业务方法 ExistsByNameAsync，同时保留原有仓储调用方，不需要新增数据表。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("1. 定义设备仓储接口", "在上一篇的 DeviceModule 中新增 IDeviceRepository.cs。继承已有通用接口，只声明设备独有的方法。这样业务代码注入一个 IDeviceRepository，既能按名称判断设备是否存在，也能调用已有的 Add、Update 和 FindAsync。",
            """
            using Scaffold.Common.Utils.Repository.Domain;

            namespace DeviceModule;

            public interface IDeviceRepository : IRepository<DeviceDbContext, Device> {
                Task<bool> ExistsByNameAsync(string name, CancellationToken token = default);
            }
            """),
        new("2. 实现查询，复用基类", "新增 DeviceRepository.cs，把 DI 提供的 DeviceDbContext 传给 Repository 基类，不要在仓储里再 new 一个上下文。ExistsByNameAsync 复用 AnyAsync，在数据库端判断是否存在，不必把整张设备表读入内存。这与授权模块中 AuthorizationGradeRepository.ExistsByLevelAsync 的写法一致。",
            """
            using Scaffold.Common.Utils.Repository.Infrastructure;

            namespace DeviceModule;

            public sealed class DeviceRepository(DeviceDbContext context)
                : Repository<DeviceDbContext, Device>(context), IDeviceRepository {
                public Task<bool> ExistsByNameAsync(string name, CancellationToken token = default) =>
                    AnyAsync(device => device.Name == name, token);
            }
            """),
        new("3. 在模块容器中注册：两个接口，一个实例", "在模块 RegisterTypes 中，用下面整段替换上一篇的 AddRepositories 注册，不要再注册一次上下文。先注册专用仓储，再让通用接口转向同一作用域的专用实例。最后调用 AddRepositories：它用 TryAddScoped 登记默认仓储，不会覆盖前面的映射，其他实体仍能得到默认实现。需要 Microsoft.Extensions.DependencyInjection、Scaffold.Common.Utils.Repository 和 .Domain 命名空间。",
            """
            servicesCollection.AddScoped<IDeviceRepository>(sp =>
                new DeviceRepository(sp.GetRequiredService<DeviceDbContext>()));
            servicesCollection.AddScoped<IRepository<DeviceDbContext, Device>>(sp =>
                sp.GetRequiredService<IDeviceRepository>());
            servicesCollection.AddRepositories<DeviceDbContext>(
                _ => new DeviceDbContext("Data Source=devices.db"),
                DeviceDbContext.VisitEntityTypes);
            """),
        new("4. 在业务服务中使用并验证", "确保设备表已按上一篇初始化。在模块中用 servicesCollection.AddScoped<DeviceService>() 注册下面的服务，从同一作用域解析后调用 AddIfMissingAsync。在空测试库中依次用同一名称调用两次，预期第一次返回 true、写入一行，第二次返回 false、不再新增。查询读取已入库记录；Add 只排队，工作单元提交成功后下一次查询才能查到。",
            """
            using Scaffold.Common.Utils.Repository.Domain;

            namespace DeviceModule;

            public sealed class DeviceService(IDeviceRepository devices, IUnitOfWork<DeviceDbContext> work) {
                public async Task<bool> AddIfMissingAsync(string name, CancellationToken token = default) {
                    if (await devices.ExistsByNameAsync(name, token)) return false;
                    devices.Add(new Device { Name = name });
                    await work.SaveChangesAsync(token);
                    return true;
                }
            }
            """),
        new("先查再写，不等于名称唯一", "上例只演示顺序调用：两个并发请求都可能在插入前查到“不存在”。若设备名称必须唯一，应为 Name 建数据库唯一索引，并在提交时处理冲突。如果业务允许重名，就不要把 ExistsByNameAsync 当作写入限制。仓储负责数据访问，是否允许重名和何时提交由业务决定。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
