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
[Description("后台任务：优先级队列与取消")]
[PageRouter<Control, DiDocsPage>(Target = "BackgroundWorkDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DiDocsDiBackgroundServiceViewModel))]
public partial class DiDocsDiBackgroundServiceViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsDiBackgroundServiceViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DiDocsDiBackgroundServiceViewModel() { }

    public string PageTitle => "依赖注入文档";
    public string Breadcrumb => "开发文档  /  容器";
    public string Title => "后台任务：优先级队列与取消";
    public string Summary => "以文件导出为例：先看一次提交如何从模块进入共享队列、按优先级执行并通知调用方，再看如何在项目里注册、提交和取消任务。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("一、工作原理｜模块提交，宿主执行", "IBackgroundWorkQueue 是模块能拿到的提交接口；它不提供取任务、启动或停止的方法。根容器持有一个 BackgroundWorkQueue，各模块向同一实例提交。另一个内部类 BackgroundWork 是宿主管理的执行器：它取出一项，等待委托结束，再取下一项。因此一个模块的长任务也会影响其他模块。"),
        new("队列如何选出下一项？", "队列用三条链表分别保存 High、Normal、Low。入队时追加到对应链表尾部；出队时从 High 开始，取第一个非空链表的头部。同档按入队顺序执行，跨档只影响尚未出队的任务。例如低优先级 A 正在执行、B 正在等待，这时高优先级 C 入队，顺序是 A → C → B。C 不会打断 A；高优先级任务持续到来时，低优先级可能长时间等待。"),
        new("队列为空或已满时会怎样？", "执行器在同一把锁内检查队列并登记唤醒信号，然后在锁外异步等待。提交方在同一把锁内入队并发出信号，因此即便执行器尚未开始等待，也不会错过这次提交。容量只统计等待项，出队即释放名额；队满时直接拒绝新任务，不会等待空位，也不会挤掉低优先级任务。"),
        new("调用方怎样知道任务结束？", "每个任务有自己的 TaskCompletionSource。EnqueueAsync 返回的是完成凭证，不是入队回执：委托正常返回，Task 才成功；抛出 OperationCanceledException，Task 变为已取消；其他异常会记入执行器日志，并由 await 重新抛给调用方。单项失败不阻止执行器取下一项。队列只在内存中，不会在进程重启后恢复任务，也不会自动重试。"),
        new("取消和停机分别影响谁？", "等待期间，调用方令牌的取消回调按链表节点直接移除任务并释放名额，无需扫描队列。若执行器已经取走任务，就改由执行令牌协作取消：调用委托前会检查一次，开始后由委托自行响应。宿主停止时先关闭队列，取消所有等待项；运行项默认同时响应用户取消和宿主停止。cancelOnStop 为 false 时只响应用户令牌，并不保证进程一定等到它完成。"),
        new("二、使用步骤｜1. 在根容器注册", "在 AddSharedService 封存共享注册之前调用 UseBackgroundWork。项目入口已经注册，无需在页面或子容器重复调用。capacity 必须大于零，默认 1024；下面的 256 表示最多等待 256 项，正在执行的一项不占名额。将示例中的导出服务注册在使用它的模块即可。", """
            using Scaffold.DependencyInjection.Background;
            using Scaffold.DependencyInjection.Shared;

            services.UseBackgroundWork(capacity: 256);
            services.AddSharedService();
            """),
        new("2. 确认宿主启动了执行器", "UseBackgroundWork 只注册 IHostedService。若入口使用 .NET Host，由根 host 的 StartAsync / RunAsync 启动，退出时由宿主停止。若桌面入口只构建 ServiceProvider，则要在应用启动、退出时分别安排根托管服务的 StartAsync、StopAsync。仅解析队列并不会启动消费；也不要在每个窗口或子容器再启动执行器。"),
        new("3. 在业务服务中提交导出", "构造函数只注入队列。work 是真正要执行的异步操作；priority 默认 Normal；cancelOnStop 默认 true；cancellationToken 来自调用方。下面直接返回队列给出的 Task，让上层知道文件何时写完。注意传给文件操作的是委托参数 token，而不是外层 userToken，否则会漏掉宿主停止信号。", """
            using Scaffold.DependencyInjection.Background;

            public sealed class ReportExporter(IBackgroundWorkQueue queue) {
                public Task ExportAsync(string path, string report, CancellationToken userToken) =>
                    queue.EnqueueAsync(token => File.WriteAllTextAsync(path, report, token),
                        WorkPriority.Normal, cancellationToken: userToken);
            }
            """),
        new("4a. 总期限：从提交前开始，排队也计时", "队列没有默认超时。这个例子的 30 秒从调用 CancelAfter 那一刻开始：它在提交之前调用，不是在执行器取出任务时调用。若排队用了 25 秒，写文件只剩约 5 秒就会收到取消请求；若到期时仍在排队，任务会被移除，不会开始写文件。运行中的写入需要响应令牌，取消不会自动回滚已写入的内容。", """
            static async Task<string> SaveReportAsync(ReportExporter exporter, string path,
                string report, CancellationToken userToken) {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(userToken);
                deadline.CancelAfter(TimeSpan.FromSeconds(30));
                try {
                    await exporter.ExportAsync(path, report, deadline.Token);
                    return "导出完成";
                } catch (OperationCanceledException) when (userToken.IsCancellationRequested) {
                    return "用户已取消导出";
                } catch (OperationCanceledException) when (deadline.IsCancellationRequested) {
                    return "已超过导出期限，任务已取消";
                } catch (OperationCanceledException) {
                    return "导出已取消（例如应用正在退出）";
                }
            }
            """),
        new("4b. 执行期限：从委托开始，排队不计时", "如果要求是“轮到导出后再给 30 秒”，用下面的写法替代 4a，不要在提交前设置定时器。即使已排队 25 秒，开始写文件时仍有完整的 30 秒。外层 userToken 仍可取消排队；内层链接执行器传入的 token，保留用户取消和宿主停止的信号。到期只是请求取消，不会强制中断委托。如果只想让调用方不再等、任务照常执行，则对返回的 Task 调用 WaitAsync(timeout)，超时后仍可观察原 Task。", """
            await queue.EnqueueAsync(async token => {
                using var executionDeadline = CancellationTokenSource.CreateLinkedTokenSource(token);
                executionDeadline.CancelAfter(TimeSpan.FromSeconds(30));
                await File.WriteAllTextAsync(path, report, executionDeadline.Token);
            }, cancellationToken: userToken);
            """),
        new("5. 处理失败，排查长时间等待", "提交时就报 InvalidOperationException：检查队列是否已满或关闭，前者可提示稍后再试，后者不应继续提交。写文件等业务异常则通过返回的 Task 传递，由调用层处理。提交成功但迟迟不完成：先确认根执行器已启动，再检查前一项是否卡住。不要在委托中提交并等待同一队列的下一项，否则唯一的执行器无法继续。需要更新界面时，在 UI 线程处理结果，不要让后台委托直接操作控件。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}