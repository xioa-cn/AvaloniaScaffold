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
[Description("IRegionBehaviorCollection：按键管理区域行为")]
[PageRouter<Control, DiDocsPage>(Target = "RegionBehaviorCollectionDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsRegionBehaviorCollectionViewModel))]
public partial class MvvmDocsRegionBehaviorCollectionViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsRegionBehaviorCollectionViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsRegionBehaviorCollectionViewModel() { }

    public string PageTitle => "区域导航文档";
    public string Breadcrumb => "开发文档  /  区域行为集合";
    public string Title => "IRegionBehaviorCollection：按键管理区域行为";
    public string Summary => "编写行为时实现 IRegionBehavior；安装行为时使用 region.Behaviors。这个集合只属于当前区域：你可以按键安装、查找、遍历和卸载行为，不必自己调用 Attach 或 Dispose。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("集合的完整接口", "IRegion.Behaviors 返回 IRegionBehaviorCollection。键是安装方为行为取的名字，不是路由 Target。接口没有可写索引器、Count、Clear 或变更事件；继承的枚举接口使它可以直接用于 foreach。",
            """
            public interface IRegionBehaviorCollection : IEnumerable<IRegionBehavior> {
                IRegionBehavior this[string key] { get; }
                bool ContainsKey(string key);
                void Add(string key, IRegionBehavior behavior);
                void Remove(string key);
            }
            """),
        new("Add：把一个实例装到一个区域", "在 UI 线程调用 Add。默认集合先设置 behavior.Key 和 behavior.Region，再按键登记，最后调用 Attach()。因此行为在 Attach 中看到的是所属区域，且此时已经可以按键查到自己。传入 null 行为、null 或空白键不合法；键已存在、同一实例以另一个键重复加入，或实例已属于其他区域，都会被拒绝。不同区域可以使用同一个键，但需要各自的行为实例。",
            """
            void InstallTrace(IRegion region, IRegionBehavior trace) {
                IRegionBehaviorCollection behaviors = region.Behaviors;
                if (!behaviors.ContainsKey("ActiveViewTrace")) {
                    behaviors.Add("ActiveViewTrace", trace);
                }
            }
            """),
        new("ContainsKey 与索引器：先判断，再取实例", "ContainsKey 只判断键是否存在，不会创建行为。this[string key] 返回 Add 时传入的原实例；键不存在会抛 KeyNotFoundException，而不是返回 null。键用 Ordinal 比较，ActiveViewTrace 和 activeviewtrace 是两个键。集合没有改名操作，修改行为的 Key 属性也不会改变字典中的键。",
            """
            var behaviors = region.Behaviors;
            if (behaviors.ContainsKey("ActiveViewTrace")) {
                IRegionBehavior trace = behaviors["ActiveViewTrace"];
                Console.WriteLine($"{trace.Region.Name} / {trace.Key}");
            }
            """),
        new("GetEnumerator：遍历行为，不是键值对", "泛型 GetEnumerator() 返回 IEnumerator<IRegionBehavior>；非泛型 IEnumerable.GetEnumerator() 则返回 IEnumerator。默认实现都枚举字典中的行为实例。要查看键，读取每个行为的 Key。",
            """
            foreach (IRegionBehavior behavior in region.Behaviors) {
                Console.WriteLine($"{behavior.Key}: {behavior.GetType().Name}");
            }
            """),
        new("Remove：先取消登记，再释放行为", "在 UI 线程调用 Remove(key)。已有行为先从集合移除；若它实现 IDisposable，集合随即调用 Dispose()。不存在的非空键无需提前判断，移除是空操作。集合不会清空行为实例的 Key 或 Region，也不会重置 RegionBehavior 的附加标志；卸载后要重新安装该基类的行为，应创建新实例。",
            """
            region.Behaviors.Remove("ActiveViewTrace");
            """),
        new("Attach 抛错时，集合会留下什么？", "默认实现捕获 Attach() 的异常，撤销刚写入的键，并对实现 IDisposable 的行为调用 Dispose()。因此不必再为失败的 Add 手动 Remove；但行为自己的 Dispose 应能清理只完成了一部分的订阅。这段回滚针对 Attach 抛错，不是对所有安装前的参数校验失败都调用 Dispose。实现见 Common/Scaffold.Mvvm/Region/Services/RegionBehaviorCollection.cs。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
