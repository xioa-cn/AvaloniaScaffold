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
[Description("IRegionBehavior 与 IRegionBehaviorCollection：编写并附加区域行为")]
[PageRouter<Control, DiDocsPage>(Target = "RegionBehaviorDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsRegionBehaviorViewModel))]
public partial class MvvmDocsRegionBehaviorViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsRegionBehaviorViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsRegionBehaviorViewModel() { }

    public string PageTitle => "区域导航文档";
    public string Breadcrumb => "开发文档  /  区域行为";
    public string Title => "IRegionBehavior 与 IRegionBehaviorCollection：让区域报告活动视图";
    public string Summary => "想知道某个区域现在显示哪一个视图，不必修改每个页面的 VM。可以把监听逻辑写成一个行为，通过 region.Behaviors.Add 附加到该区域；不再需要时按键移除。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("IRegionBehavior：行为从哪里得到区域？", "接口只有三个成员。Key 是行为在本区域集合中的键，不是区域名或路由 Target；Region 是所属区域；Attach() 是开始工作的入口。两项属性虽然可写，通常应由集合在 Add 时赋值。附加后不要改 Key：集合仍按添加时的字典键查找。接口没有 Detach()，需要解除订阅时可另外实现 IDisposable。",
            """
            public interface IRegionBehavior {
                string Key { get; set; }
                IRegion Region { get; set; }
                void Attach();
            }
            """),
        new("编写行为：报告当前视图，再监听变化", "继承现有的 RegionBehavior，只需重写 OnAttach()。下面先订阅 ActiveViews.CollectionChanged，再读一次当前状态：即使行为是在页面激活之后才安装，也能报告已有视图。活动集合变空是有效状态，不要直接读 ActiveViews[0]。",
            """
            using System;
            using System.Collections.Specialized;
            using Scaffold.Mvvm.Region.Services;

            public sealed class ActiveViewTraceBehavior : RegionBehavior, IDisposable {
                public const string BehaviorKey = "ActiveViewTrace";

                protected override void OnAttach() {
                    Region.ActiveViews.CollectionChanged += OnActiveChanged;
                    Report();
                }

                private void OnActiveChanged(object? sender, NotifyCollectionChangedEventArgs args) => Report();

                private void Report() {
                    var active = Region.ActiveViews;
                    var name = active.Count == 0 ? "无活动视图" : active[0].GetType().Name;
                    Console.WriteLine($"{Region.Name}：{name}");
                }

                public void Dispose() => Region.ActiveViews.CollectionChanged -= OnActiveChanged;
            }
            """),
        new("安装与查找：使用已有区域的 Behaviors", "每个默认 Region 都有自己的行为集合。在 UI 线程执行下面的安装代码，region 是已经取得的 IRegion。Add 依次设置 Key 和 Region、将行为放入集合、调用 Attach()；不需要自己再调用 Attach()。ContainsKey 适合安装前检查，只读索引器返回实际登记的实例。集合继承 IEnumerable<IRegionBehavior>，可用 foreach 或泛型、非泛型 GetEnumerator 枚举行为，不是枚举键值对。",
            """
            var behaviors = region.Behaviors;
            var key = ActiveViewTraceBehavior.BehaviorKey;
            if (!behaviors.ContainsKey(key)) {
                behaviors.Add(key, new ActiveViewTraceBehavior());
            }

            var installed = behaviors[key];
            foreach (var behavior in behaviors) {
                Console.WriteLine($"{behavior.Region.Name} / {behavior.Key}");
            }
            """),
        new("移除：由安装方结束监听", "不再需要监听时，在 UI 线程调用 Remove(string key)。默认集合先删除登记，再对实现 IDisposable 的行为调用 Dispose()；键不存在时不做事。不要只取消页面激活就当作已经卸载了区域行为，也不要假定从管理器移除区域会逐个释放行为。若要重新安装上面的行为，请创建新实例：RegionBehavior.Attach() 在第一次成功后会直接返回，Remove 不会重置它的附加状态。",
            """
            region.Behaviors.Remove(ActiveViewTraceBehavior.BehaviorKey);
            """),
        new("集合 API 与失败处理", "键使用 Ordinal 比较，区分大小写。索引器读取不存在的键会抛 KeyNotFoundException，不确定时先用 ContainsKey。Add 要求非空白键和非 null 行为；重复键、同一集合中用另一个键登记同一实例、行为已属于另一个区域，都会抛 InvalidOperationException。不同区域可以用同一个键，但应分别创建实例。如果 Attach() 抛错，集合会撤销该登记，并对 IDisposable 行为调用 Dispose()；因此清理代码也要能处理只完成了一部分的订阅。",
            """
            IRegionBehavior this[string key] { get; }
            bool ContainsKey(string key);
            void Add(string key, IRegionBehavior behavior);
            void Remove(string key);
            """),
        new("源码对照", "Common/Scaffold.Mvvm/Region 下的 IRegionBehavior.cs 和 IRegionBehaviorCollection.cs 定义接口。Services/RegionBehavior.cs 的 Attach() 校验 Region 和 Key，调用 OnAttach() 成功后才标记已附加；自己直接实现接口时不会自动获得这层保护。Services/RegionBehaviorCollection.cs 定义添加顺序、失败回滚和移除时的释放规则。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
