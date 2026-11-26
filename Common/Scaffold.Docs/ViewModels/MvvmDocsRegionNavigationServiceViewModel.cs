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
[Description("IRegionNavigationService 与 INavigateAsync：单区域导航与事件")]
[PageRouter<Control, DiDocsPage>(Target = "RegionNavigationServiceDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsRegionNavigationServiceViewModel))]
public partial class MvvmDocsRegionNavigationServiceViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsRegionNavigationServiceViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsRegionNavigationServiceViewModel() { }

    public string PageTitle => "区域导航文档";
    public string Breadcrumb => "开发文档  /  区域导航服务";
    public string Title => "IRegionNavigationService 与 INavigateAsync：观察一个区域的导航";
    public string Summary => "要打开哪个页面，由路由 Target 决定；在哪个区域打开，由发起请求的服务决定。三个事件观察这个服务上的导航，而完成回调只回答一个问题：我发出的这次请求结果如何？";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("在已有区域打开文档页", "下面的方法在 UI 线程调用，传入已挂载的 IRegion 和已注册文档路由的宿主。region.RequestNavigate 会转交给 region.NavigationService，两种写法选一种，不要重复调用。只有页面 Target 进入 URI，不需要再传区域名。",
            """
            void OpenViewsDocs(IRegion region) {
                INavigateAsync navigator = region.NavigationService;
                navigator.RequestNavigate(new Uri("RegionViewsDocs", UriKind.Relative), result => {
                    if (result.Error is { } error) Console.WriteLine(error.Message);
                    else if (result.Result == true) Console.WriteLine($"已打开 {result.Context.Uri}");
                    else Console.WriteLine("本次导航已取消");
                });
            }
            """),
        new("INavigateAsync：唯一的方法", "target 是已注册的目标 URI，可带查询参数。navigationParameters 可省略：导航上下文先解析 URI 查询，再追加对象参数，同名条目保留。navigationCallback 必填。方法返回 void 而非 Task：无需等待确认时，回调可能在方法返回前执行；等待离开确认时，它可能稍后执行。确认者可在后台线程答复，默认服务会切回 UI 线程继续。",
            """
            void RequestNavigate(Uri target, Action<NavigationResult> navigationCallback,
                NavigationParameters? navigationParameters = null);
            """),
        new("IRegionNavigationService：三个属性", "Region 是服务绑定的区域。默认实现未绑定时读取会抛 InvalidOperationException；赋 null 抛 ArgumentNullException，重新绑定同一区域允许，换到不同区域则被拒绝。IsNavigating 表示本区域有已受理但未结束的请求，等待离开确认期间仍为 true。Journal 是此服务专属的导航历史；普通成功导航在 Navigated 之后、完成回调之前记录，后退和前进重放不追加新记录。",
            """
            IRegion Region { get; set; }
            bool IsNavigating { get; }
            IRegionNavigationJournal Journal { get; }
            """),
        new("Navigating：已找到路由，还没有询问是否离开", "服务先置 IsNavigating=true，取得区域和路由注册，并收集当前活动视图的离开确认者，才发出 Navigating。此时还没有做目标权限检查，也没有解析或激活目标页面。事件参数没有 Cancel 属性；需要阻止离开时，实现 IConfirmNavigationRequest，而不是靠事件返回值。"),
        new("Navigated：目标已激活，但历史还没有写入", "所有确认通过后，服务核对活动视图未改变，检查权限，复用或解析目标。随后通知旧页面 OnNavigatedFrom，按需加入并激活目标，调用目标的 OnNavigatedTo，才发出 Navigated。此时 IsNavigating 仍为 true，不能在这里把 Journal 当作本次请求已经提交的证明。要在成功后立刻发起下一次请求，应放在完成回调里。"),
        new("NavigationFailed：流程异常，不是用户取消", "默认服务把受理后的异常装入 NavigationResult，先将 IsNavigating 置为 false，再发出 NavigationFailed，最后在 finally 中执行原请求的回调。例如：目标未注册时直接发出 NavigationFailed，没有 Navigating；权限不足时则先有 Navigating。激活、OnNavigatedTo 或 Navigated 订阅者抛错时，服务会尝试恢复原活动视图再上报失败，所以已经观察到 Navigated 也不能代替最终结果。"),
        new("哪些请求没有失败事件？", "确认者答复 false：已发出的 Navigating 后面只有取消回调（Result=false，Error=null），没有 Navigated 或 NavigationFailed。区域正忙：第二个请求不排队，不发三个事件，立即回调 Result=false，Error 为 InvalidOperationException，原请求继续等待。线程不正确、target 或回调为 null 则在受理前直接抛异常，不走事件或完成回调。完成回调自身抛错不会被转换成第二次失败通知。"),
        new("三个事件怎样订阅和解除", "事件的 sender 都是发起导航的服务。Navigating 和 Navigated 共用 RegionNavigationEventArgs，其只读属性 NavigationContext 提供 Uri、Parameters 和 NavigationService。NavigationFailed 使用 RegionNavigationFailedEventArgs：NavigationContext 是本次上下文，Error 是异常，Result 是传给回调的同一个 NavigationResult，不是布尔值。两个事件参数类型位于 Scaffold.Mvvm.Region，服务接口位于 Scaffold.Mvvm.Navigation。",
            """
            Action Observe(IRegionNavigationService service) {
                void Starting(object? sender, RegionNavigationEventArgs args) =>
                    Console.WriteLine($"开始：{args.NavigationContext.Uri}");
                void Entered(object? sender, RegionNavigationEventArgs args) =>
                    Console.WriteLine($"已进入：{args.NavigationContext.Uri}");
                void Failed(object? sender, RegionNavigationFailedEventArgs args) =>
                    Console.WriteLine($"失败：{args.NavigationContext.Uri}，{args.Error.Message}");

                service.Navigating += Starting;
                service.Navigated += Entered;
                service.NavigationFailed += Failed;
                return () => {
                    service.Navigating -= Starting;
                    service.Navigated -= Entered;
                    service.NavigationFailed -= Failed;
                };
            }
            """),
        new("阅读源码", "从 Common/Scaffold.Mvvm 下的 Navigation/INavigateAsync.cs 和 Navigation/IRegionNavigationService.cs 查看完整接口。事件时序、重入和失败处理见 Navigation/Services/RegionNavigationService.cs 的 Navigate；事件载荷见 Region/RegionNavigationEventArgs.cs 与 Region/RegionNavigationFailedEventArgs.cs。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
