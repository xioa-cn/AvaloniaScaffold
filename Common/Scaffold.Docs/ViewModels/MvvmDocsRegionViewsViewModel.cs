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
[Description("IRegion 与 IViewsCollection：管理区域中的视图")]
[PageRouter<Control, DiDocsPage>(Target = "RegionViewsDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsRegionViewsViewModel))]
public partial class MvvmDocsRegionViewsViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsRegionViewsViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsRegionViewsViewModel() { }

    public string PageTitle => "区域导航文档";
    public string Breadcrumb => "开发文档  /  区域视图";
    public string Title => "IRegion 与 IViewsCollection：加入区域不等于激活";
    public string Summary => "Views 回答“区域里有哪些视图实例”，ActiveViews 回答“现在激活了哪个实例”。当前 Region 是单活动视图区域：可以保留多个成员，但活动成员最多一个，也可以一个都没有。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("IRegion 的五个属性", "Name 可读写，标识区域，不是视图名称或路由 Target。Views 是全部已加入成员；ActiveViews 是其中正在活动的成员，两者都是只读属性，返回实时集合而不是快照。NavigationService 可读写，赋值不能为 null：Region 会把服务的 Region 设为自身，默认导航服务拒绝绑定第二个区域。Behaviors 只读，返回本区域的行为集合，可按键添加、查询和移除行为。",
            """
            string Name { get; set; }
            IViewsCollection Views { get; }
            IViewsCollection ActiveViews { get; }
            IRegionNavigationService NavigationService { get; set; }
            IRegionBehaviorCollection Behaviors { get; }
            """),
        new("从一个空区域开始", "在 UI 线程运行下面的示例；regions 是已有的 IRegionManager，ViewDemo 是本示例新建的区域名，不能与已有挂载点重名。若要操作已挂载的区域，可直接取 regions.Regions[区域名]。Name 标识区域，Behaviors 是该区域的行为集合，NavigationService 是它专属的导航服务。以下片段按顺序使用同一实例。",
            """
            IRegion region = regions.CreateRegion("ViewDemo");
            var list = new TextBlock { Name = "ListView", Text = "订单列表" };
            var details = new TextBlock { Name = "DetailView", Text = "订单详情" };
            region.Add(list);
            region.Add(details);
            """),
        new("Add 与 GetView：按引用加入，按名称查找", "此时 Views 有两个成员，ActiveViews 为空。重复 Add 同一实例不会增加成员。Add 默认取 Avalonia 控件的非空 Name，没有则用类型名。GetView 区分大小写，返回已加入的实例，不会按路由查找或从 DI 新建对象；名称不存在会抛 KeyNotFoundException。不同实例同名时都能进入 Views，但名称只指向先加入者，移除它也不会自动指向后者。",
            """
            var found = region.GetView("DetailView");
            System.Diagnostics.Debug.Assert(ReferenceEquals(found, details));
            """),
        new("Activate 与 Deactivate：跟踪两份集合", "激活列表后，Views 仍为列表和详情，ActiveViews 只有列表。接着激活详情，会先停用列表，再让详情成为唯一活动项。两个示例控件都没有要求停用时移除，所以最后停用详情后，Views 仍有两个成员，ActiveViews 为空。未加入的实例不能激活；对非活动实例调用 Deactivate 则不会改变集合。",
            """
            region.Activate(list);
            region.Activate(details);
            System.Diagnostics.Debug.Assert(ReferenceEquals(region.ActiveViews[0], details));
            region.Deactivate(details);
            System.Diagnostics.Debug.Assert(region.Views.Count == 2 && region.ActiveViews.Count == 0);
            """),
        new("Remove 与 KeepAlive：何时真正移出区域？", "Remove 会删除成员、活动状态以及指向它的名称映射，不会激活其他成员，也不会调用 Dispose。Deactivate 通常只取消活动状态；如果页面自身的 IRegionMemberLifetime，或页面通过 IScaffoldDataContext 提供的上下文，声明 KeepAlive=false，停用也会触发移除。手动切换视图不会替你执行离开确认或写入导航历史；需要这些流程时，应使用继承自 INavigateAsync 的 RequestNavigate。",
            """
            region.Remove(details);
            System.Diagnostics.Debug.Assert(region.Views.Count == 1 && region.ActiveViews.Count == 0);
            """),
        new("IViewsCollection：只读，但可以观察变化", "Views 和 ActiveViews 都实现 IReadOnlyList<object> 和 INotifyCollectionChanged。可以读取 Count、按索引访问、遍历，也可以分别订阅 CollectionChanged。要观察成员增减就监听 Views，要观察活动项切换就监听 ActiveViews；切换活动项不一定改变 Views。不要将集合强转为可写列表，修改应通过 IRegion。以下示例接续上一步，激活留下的列表并在结束后解除订阅。",
            """
            void OnActiveChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs args) {
                Console.WriteLine($"{args.Action}：当前活动数 {region.ActiveViews.Count}");
            }

            region.ActiveViews.CollectionChanged += OnActiveChanged;
            try {
                region.Activate(list);
            } finally {
                region.ActiveViews.CollectionChanged -= OnActiveChanged;
            }
            """),
        new("IViewsCollection 的完整读取接口", "该接口没有额外声明成员。Count 是当前元素数；this[int index] 从 0 起取实例，当前实现越界会抛 ArgumentOutOfRangeException。泛型和非泛型 GetEnumerator 都枚举当前成员，foreach 即可使用。CollectionChanged 是集合变更事件，不是视图自身的属性变更事件。",
            """
            int Count { get; }
            object this[int index] { get; }
            IEnumerator<object> GetEnumerator();                 // IEnumerable<object>
            System.Collections.IEnumerator IEnumerable.GetEnumerator(); // 非泛型接口
            event NotifyCollectionChangedEventHandler? CollectionChanged;
            """),
        new("具体实现才有的 API：显式名称与 IList", "Region(IRegionNavigationService navigationService) 创建行为集合并绑定导航服务。只有具体类 Region 公开 Add(object view, string viewName)，可以让查询名不同于控件 Name；名称不能为 null、空串或纯空白。重复添加同一引用会直接返回，不会为它新增别名。ViewsCollection 还显式实现非泛型 IList 以支持 ItemsSource：Contains、IndexOf 按引用查询，CopyTo 复制引用；索引只能读，IsReadOnly 和 IsFixedSize 都为 true，IsSynchronized 为 false，SyncRoot 来自底层集合。写索引、Add、Clear、Insert、Remove、RemoveAt 均抛 NotSupportedException。这些不是 IViewsCollection 增加的成员。",
            """
            if (region is Scaffold.Mvvm.Region.Services.Region concrete) {
                var preview = new TextBlock { Text = "订单预览" };
                concrete.Add(preview, "Preview");
                System.Diagnostics.Debug.Assert(ReferenceEquals(region.GetView("Preview"), preview));
                region.Remove(preview);
            }
            """),
        new("操作边界：重复调用、空值与线程", "当前 Region 的 Add、Activate、Deactivate、Remove 要在 UI 线程调用。Add(null) 和 Remove(null) 抛 ArgumentNullException；Activate 对未加入的实例抛 InvalidOperationException，重复激活当前实例不会重复加入或通知。Deactivate 对非活动实例不做事；停用活动实例时优先读取视图自身的 IRegionMemberLifetime，仅当视图未实现该接口才查询 IScaffoldDataContext。Remove 对不在区域中的非空实例不做事。GetView(null) 抛 ArgumentNullException；其他未登记的名称抛 KeyNotFoundException。"),
        new("继承的方法：RequestNavigate 不是 Activate 的别名", "IRegion 从 INavigateAsync 继承下面的方法。Region 将三个参数原样交给 NavigationService：target 是已注册路由的 URI，不是 GetView 的名称；navigationCallback 接收成功、取消或失败结果；navigationParameters 是可选的附加参数，默认 null。返回类型是 void，不是 Task。默认服务要求在 UI 线程发起，target 和回调均不能为 null。",
            """
            void RequestNavigate(Uri target, Action<NavigationResult> navigationCallback,
                NavigationParameters? navigationParameters = null);
            """),
        new("源码对照", "接口：Common/Scaffold.Mvvm/Region 下的 IRegion.cs、IViewsCollection.cs，以及 Navigation/INavigateAsync.cs（相对于 Common/Scaffold.Mvvm）。默认实现：Region/Services/Region.cs、Region/Services/ViewsCollection.cs；导航委托的处理见 Navigation/Services/RegionNavigationService.cs。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
