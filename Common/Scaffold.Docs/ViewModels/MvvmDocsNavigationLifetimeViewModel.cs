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
[Description("离开确认与页面保留")]
[PageRouter<Control, DiDocsPage>(Target = "NavigationLifetimeDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsNavigationLifetimeViewModel))]
public partial class MvvmDocsNavigationLifetimeViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsNavigationLifetimeViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsNavigationLifetimeViewModel() { }

    public string PageTitle => "区域导航文档";
    public string Breadcrumb => "开发文档  /  区域导航";
    public string Title => "离开确认与页面保留：先问能否走，再决定留不留";
    public string Summary => "编辑器有未保存的文本时，用户点了另一个页面。IConfirmNavigationRequest 决定这次切换是否继续；只有切换到另一个实例、原页面失活时，区域才检查 IRegionMemberLifetime.KeepAlive。保留页面不等于保存文件，允许离开也不等于丢弃草稿。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("从真实编辑器的 Dirty 判断出发", "ModulePageViewModel 用下面的条件判断模块配置有没有修改，目前用它控制保存按钮，并没有实现离开确认。下面是给这类编辑器增加确认栏的示例，不是说现有模块管理页已经会弹窗。",
            """
            private bool Dirty => _original != null && _original != Document.Text;
            """),
        new("第一问：现在允许离开吗？", "让编辑 VM 实现 IConfirmNavigationRequest（它继承 INavigationAware）。以下成员演示确认部分，其余三个导航方法按页面需要实现。未编辑时立即放行；有修改时显示确认栏，两个按钮分别绑定 StayCommand 和 LeaveCommand。context 描述即将前往的目标；用户作出选择前，不要再次调用 RequestNavigate 来完成这次请求。",
            """
            private Action<bool>? _pendingLeave;
            [ObservableProperty] public partial bool ShowLeavePrompt { get; set; }

            public void ConfirmNavigationRequest(NavigationContext context, Action<bool> continuationCallback) {
                if (!Dirty) {
                    continuationCallback(true);
                    return;
                }
                _pendingLeave = continuationCallback;
                ShowLeavePrompt = true;
            }

            [RelayCommand] private void Stay() => AnswerLeave(false);
            [RelayCommand] private void Leave() => AnswerLeave(true);

            private void AnswerLeave(bool allowed) {
                var resume = _pendingLeave;
                _pendingLeave = null;
                ShowLeavePrompt = false;
                resume?.Invoke(allowed);
            }
            """),
        new("回调不是提示消息，而是继续这次导航的开关", "RegionNavigationService 按顺序询问当前活动页的确认参与者。false 使本次请求以 Result=false、Error=null 结束，不调用此次切换的 OnNavigatedFrom 或 OnNavigatedTo，也不新增历史记录。true 只表示当前参与者放行；其他确认者和后续检查仍可能阻止切换。每条交互路径都要回答，包括关闭确认框；一直不回答会让本区域保持等待，再次导航会失败。"),
        new("第二问：失活后是否保留？", "Region.Deactivate 先将原页面移出 ActiveViews。KeepAlive 为 true（或没有找到该接口）时，页面仍在 Views 中，回访可以参与 IsNavigationTarget 复用判断；为 false 时，从区域移除。Remove 不会调用 Dispose，也不会清空 DI 单例或删除已保存的数据。如果每次打开都要得到新编辑器，应同时检查页面和有状态 VM 的 DI 生命周期。下面演示把策略直接放在页面上。",
            """
            using Scaffold.Mvvm.Region;

            public partial class EditorPage : IRegionMemberLifetime {
                public bool KeepAlive => false;
            }
            """),
        new("接口放在哪里？当前源码的两条查找路径不同", "确认阶段：VM 主导的路由检查页面当前的 DataContext；普通页面路由检查页面及其通过 IScaffoldDataContext 提供的上下文。保留阶段：Region.Deactivate 总是先看页面自身的 IRegionMemberLifetime，仅当页面未实现时才通过 IScaffoldDataContext.GetDataContext() 查找。它不会直接读取任意 Control.DataContext。因此对没有实现 IScaffoldDataContext 的共用页面，只在 VM 上写 KeepAlive=false 不会生效。"),
        new("对照三种操作结果", "选“留下”：切换取消，原页面仍是活动页，KeepAlive 不参与。选“离开”且 KeepAlive=true：成功切换后原页面留在区域中，草稿可以随实例保留，但并未写盘。选“离开”且 KeepAlive=false：成功切换后原页面从区域移除。若按钮承诺“保存后离开”，应先完成保存，仅在写入成功后回答 true；若承诺“放弃修改”，则要明确还原编辑状态，而不是把 KeepAlive 当作撤销操作。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
