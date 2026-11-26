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
[Description("IRegionNavigationJournal：后退与前进")]
[PageRouter<Control, DiDocsPage>(Target = "RegionNavigationJournalDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsRegionNavigationJournalViewModel))]
public partial class MvvmDocsRegionNavigationJournalViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsRegionNavigationJournalViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsRegionNavigationJournalViewModel() { }

    public string PageTitle => "区域导航文档";
    public string Breadcrumb => "开发文档  /  导航历史";
    public string Title => "IRegionNavigationJournal：区域导航历史完整接口";
    public string Summary => "在同一区域依次打开 A、B、A，按后退应回到 B，而不是关闭 A 的标签。Journal 记录区域成功导航的顺序；宿主的 OpenTabs 管理当前打开的标签。它们回答的是两个不同的问题。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("完整声明：三个只读属性，三个方法", "接口位于 Scaffold.Mvvm.Region；NavigationContext 和 NavigationResult 位于 Scaffold.Mvvm.Navigation。业务代码通过区域的导航服务取得 Journal。接口不公开历史列表、索引或条数，也没有手动追加记录的方法。",
            """
            using Scaffold.Mvvm.Navigation;

            namespace Scaffold.Mvvm.Region;

            public interface IRegionNavigationJournal {
                bool CanGoBack { get; }
                bool CanGoForward { get; }
                NavigationContext? CurrentEntry { get; }
                void GoBack(Action<NavigationResult> navigationCallback);
                void GoForward(Action<NavigationResult> navigationCallback);
                void Clear();
            }
            """),
        new("先找到正确区域的 Journal", "RegionManager 创建区域时会为它创建独立的导航服务和日志。知道宿主区域名时，可从 Regions 查找；若已在 OnNavigatedTo 中，直接用 context.NavigationService.Journal，尤其适合局部管理器中的页面。两个窗口即便使用同名区域，也不能假定它们共用历史。",
            """
            if (!regions.Regions.ContainsRegionWithName("MainContent")) return;
            var journal = regions.Regions["MainContent"].NavigationService.Journal;
            var currentUri = journal.CurrentEntry?.Uri.OriginalString;
            """),
        new("CanGoBack：当前位置之前有记录吗？", "必须同时满足三个条件：当前不是第一条或空历史、日志不在回放、区域导航服务不忙。首次成功打开 A 后为 false，继续成功打开 B 后为 true。它判断的是能否尝试，不会预先询问未保存页面是否同意离开。"),
        new("CanGoForward：当前位置之后有记录吗？", "必须有当前位置、其后还有记录，且日志未在回放、区域未在导航。普通导航 A → B 后位于末尾，此时为 false；成功后退到 A 后为 true。接口没有可用性变化事件；若用于按钮的 CanExecute，应在导航完成或回放回调中重新查询并通知按钮。"),
        new("CurrentEntry：获取当前位置的上下文快照", "返回 NavigationContext?，不是页面或标签。空历史或 Clear 后返回 null。当前实现每次读取都会复制当前项：保留区域导航服务、原始 URI 和已合并的参数，不再次解析查询串。修改返回集合的条目不会改写历史；引用类型的参数值没有被深拷贝。",
            """
            if (journal.CurrentEntry is { } entry) {
                Console.WriteLine(entry.Uri.OriginalString);
                foreach (var parameter in entry.Parameters)
                    Console.WriteLine($"{parameter.Key} = {parameter.Value}");
            }
            """),
        new("GoBack(callback)：重放上一项", "在 UI 线程调用，传入非空回调；返回类型是 void，不表示已经完成。它用上一项保存的 URI 和参数重新导航，不是取出旧控件。回放可能等待离开确认；只有回调结果为成功才把当前位置移到上一项，且不新增记录。"),
        new("GoForward(callback)：重放下一项", "调用约束与后退相同，但目标是当前位置之后的一项。若后退到 A 后请求前进到 B，被取消或失败时仍停在 A。回调中的 result.Context 描述这次回放请求；journal.CurrentEntry 才是已提交的位置。不要在调用前自行递增索引。"),
        new("没有可回放项、取消和失败如何区分？", "当前实现遇到越界、正在回放或区域正在导航时，不发起新导航，直接回调 Result=false、Error=null。上下文取当前项；连当前项也没有时使用空的相对 URI。真正开始回放后，离开被拒绝也可能得到 false 且无异常，因此不能把所有 false 都提示成“用户取消”。发生导航异常时检查 Error。两个方法传 null 回调都会抛出 ArgumentNullException。"),
        new("调用 GoBack / GoForward，等回调再判断", "以下方法适合从 UI 线程上的按钮命令调用。CanGoBack 和 CanGoForward 表示当前是否可发起请求，不保证用户一定同意离开。回放走正常导航流程，目标激活成功才移动历史位置；若取消或失败，原位置不变。回调中再读取两个标志即可刷新按钮状态。",
            """
            void MoveInHistory(IRegionNavigationJournal journal, bool backward) {
                if (backward ? !journal.CanGoBack : !journal.CanGoForward) return;

                void Completed(NavigationResult result) {
                    Status = result.Result == true ? $"当前位置：{journal.CurrentEntry?.Uri}"
                        : result.Error?.Message ?? "未切换历史记录";
                }

                if (backward) journal.GoBack(Completed);
                else journal.GoForward(Completed);
            }
            """),
        new("回放不追加记录，新导航会截断前进分支", "假设成功访问 A → B → C。后退一次回到 B，C 仍可前进；此时若改为普通导航并成功打开 D，历史变为 A → B → D，C 不再是前进目标。记录保存的是 URI 和合并后的参数条目，不是页面控件或编辑状态。CurrentEntry 返回当前上下文的副本；没有记录时为 null，参数对象本身不做深拷贝。"),
        new("Clear()：清空本区域的日志", "在 UI 线程调用，无参数、无返回值。若区域正在导航，会抛出 InvalidOperationException，而不是排队等待。成功后 CurrentEntry 为 null，CanGoBack 和 CanGoForward 都为 false；当前页面仍然显示，输入、其他区域的历史和宿主标签均不受影响。下一次成功的普通导航会成为新的第一项。",
            """
            journal.Clear();
            System.Diagnostics.Debug.Assert(journal.CurrentEntry is null);
            System.Diagnostics.Debug.Assert(!journal.CanGoBack && !journal.CanGoForward);
            """),
        new("对照宿主：直接后退不会替你切换标签状态", "MainPageViewModel 向 MainContent 发起普通导航，成功后按 Target 查找或新增 OpenTabs 条目。A → B → A 会留下三次成功访问，却不需要三个标签。关闭当前标签时，宿主会导航到相邻标签，再移除被关闭的条目；它不是调用 GoBack。反过来，直接调用 Journal.GoBack 只要求区域回放，不会执行宿主更新选中标签的逻辑。如在主窗口添加后退按钮，应在成功回调里同步宿主状态，不要用 OpenTabs 的下标推断历史位置。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
