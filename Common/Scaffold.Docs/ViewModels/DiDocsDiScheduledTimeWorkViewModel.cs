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
[Description("定点后台任务：单次与每日调度")]
[PageRouter<Control, DiDocsPage>(Target = "ScheduledTimeWorkDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DiDocsDiScheduledTimeWorkViewModel))]
public partial class DiDocsDiScheduledTimeWorkViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsDiScheduledTimeWorkViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DiDocsDiScheduledTimeWorkViewModel() { }

    public string PageTitle => "依赖注入文档";
    public string Breadcrumb => "开发文档  /  容器";
    public string Title => "定点后台任务：单次与每日调度";
    public string Summary => "“明早八点出一份报表”和“每天八点汇总”是两种计划。先看谁负责等到八点，再看模块怎样登记、取消和观察结果。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("一、工作原理｜模块登记，Host 执行", "同一 Host 的模块共享 IScheduledTimeWork，不同 Host 各有自己的调度队列。登记时按到期时间排序，执行器只等待最近的一项；新计划更早到期时会唤醒执行器重算。等待不占并发名额，默认最多同时执行 4 项。同一个每日计划要等本次结束才安排下一次。"),
        new("等待索引：计划与本轮条目为什么分开？", "ScheduledTimeQueue 保存计划，ScheduledTimeWork 负责执行，ScheduledPlanIndex 只索引等待项。每次入队都把 (Due, Sequence) 的快照加入 SortedSet，因此每日任务重算 Due 不会破坏树中的键。相同时刻按登记序号出队，但多 worker 不保证完成顺序；新登记的过期任务可以排在旧任务前面，不能抢占正在执行的工作。"),
        new("取项与唤醒：为什么不会错过更早的任务？", "TakeDueAsync 在同一把锁内检查队首、移除到期项、解除取消登记。若取消回调先移除该项，就不再执行；若 worker 先取走，则由执行令牌处理取消。没有到期项时，锁内捕获本轮信号 Task，锁外等待；Wake 即使先于 await 完成，捕获的 Task 仍为已完成。空队列无限等待；有未来项时才至多每秒复查一次墙上时钟，这不是固定一秒的派发延迟。"),
        new("单次看具体时刻，每日看本地钟点", "ScheduleOnceAsync 接收 DateTimeOffset，表示带 UTC 偏移的具体时刻；时刻已过就尽快执行。ScheduleDailyAsync 接收 TimeOnly，按调度器的本地时区计算：今天 08:00 尚未到就从今天开始，已经过了就从明天开始，而不是从登记起每隔 24 小时执行。夏令时跳过的钟点当日不执行；重复的钟点选较早的一次。"),
        new("重复钟点如何区分？", "回拨时两次显示的本地钟点完全相同。Earlier 指 UTC 时间轴上第一次出现，Later 指第二次出现，而不是比较本地表盘上的时分。"),
        new("跨日补跑和停止如何记账？", "昨天 23:59 的任务在今天 00:01 补跑，仍计入昨天，今天 23:59 的计划保留。等待项按实际到期时刻出队，相同时按计划登记序号。新提交的过期任务可能排在先登记的任务之前，不抢占已经运行的任务。Host 停止时取消等待项，向运行项发出取消请求；单次委托正常返回就记成功，抛出取消异常才记取消。停止后的队列不复用，重新启动应用应构建新的 Host。"),
        new("一次执行结束，不等于整个计划结束", "单次计划成功后，其 Task 完成；业务异常通过 await 传回。每日计划返回的是整个计划的 Task，第一次执行成功并不会让它完成。某天执行失败且计划未取消时，执行器记录错误，不重试当天，继续安排下一次。计划不持久化，应用重启后需要重新登记。"),
        new("任务和通知回调内不要嵌套登记", "运行中的业务委托和通知回调不能向同一调度器登记单次或每日计划，即使不 await 也会抛出 InvalidOperationException。需要顺序执行子任务时，直接 await 子任务的业务方法并传入当前令牌。"),
        new("通知积压与监控", "默认 BoundedWait：队满等空位。Unbounded：任务不等空位，但持续过载会增加内存。BoundedDropWrite：队满不等、丢新通知，并计入 schedule.notifications.dropped。三者均不保证进程退出后的送达。回调不响应取消时，即使读取器已超时，实际调用仍占执行槽直到返回。单次任务可用 OnFailure 或 OnFailureAsync 观察异常，原 Task 仍以业务异常结束。Meter 名为 Scaffold.ScheduledTimeWork，包含待调度数量、调度偏差（毫秒）、跳过、失败和读取重试。"),
        new("故障与超时", "RunTimeout 通过令牌请求业务取消，不强杀线程。工作响应期限抛出取消异常且计划未取消时，转换为 TimeoutException；忽略令牌并正常返回不会被判超时。每日任务默认继续，可设置 StopOnFailure 停止计划。通知取得执行槽后开始计时，线程池排队与执行共用 30 秒期限；超时的委托暂停投递 60 秒。普通连续失败三次也暂停 60 秒。实际调用数最多为通知并发数的两倍，包含超时后仍运行的回调。槽满时 BoundedWait 和 Unbounded 等待，只有 BoundedDropWrite 因槽满丢弃。连续六次读取失败会关闭队列、请求取消运行项并向 Host 报告故障，不等待不合作的业务委托退出。"),
        new("故障边界与隔离", "全局读取故障关闭调度器时，仍在队列中的单次和每日计划均以异常结束；正常停机则取消等待项。已出队的任务不在批量处理范围内。每日计划找不到下一次可表示的日期时直接失败，不会重新入队。通知熔断按委托对象身份计数，要共享失败历史请复用同一个委托对象。所有业务任务共享 maxConcurrency，并不为快任务预留名额。"),
        new("二、使用步骤｜1. 在根容器注册", "桌面入口已在 AddSharedService 之前注册，无需在模块重复调用。AddScheduledTimeWork 只注册共享接口和托管执行器；host.StartAsync() 才启动消费，桌面退出时由 host.StopAsync() 请求停止。", """
            using Scaffold.DependencyInjection.Background;

            services.AddScheduledTimeWork(maxConcurrency: 4, notificationConcurrency: 4,
                bufferMode: NotificationBufferMode.BoundedDropWrite);
            services.AddSharedService();
            """),
        new("2. 注入接口，登记一份报表", "把业务方法作为委托传入，不要先调用它。下面两种计划都把执行器提供的令牌传给文件操作，这样用户取消计划或 Host 停止时，正在进行的写入也能响应。", """
            public sealed class ReportJobs(IScheduledTimeWork scheduler) {
                public Task WriteOnceAsync(string path, DateTimeOffset at, CancellationToken stop) =>
                    scheduler.ScheduleOnceAsync(at,
                        token => File.WriteAllTextAsync(path, "单次报表", token), stop);

                public Task WriteDailyAsync(string path, CancellationToken stop) =>
                    scheduler.ScheduleDailyAsync(new TimeOnly(8, 0), token =>
                        File.AppendAllTextAsync(path, $"{DateTimeOffset.Now:g} 已汇总\n", token), stop);
            }
            """),
        new("单次任务：过期后还需要执行吗？", "默认仍尽快执行。若报表过期就没有价值，可显式设置容限；返回 SkippedLate 表示没有调用委托，Executed 才表示委托正常返回。OnceWorkOptions 也可设置 OnSkipped 或 OnSkippedAsync；结果不等待回调执行完毕。取消和异常仍通过 await 传递。", """
            OnceWorkResult result = await scheduler.ScheduleOnceAsync(at, WriteReportAsync, stop.Token,
                new OnceWorkOptions(MaxLateness: TimeSpan.FromMinutes(2)));
            """),
        new("每日计划策略：时区、迟到与失败通知", "默认使用本地时区；重复钟点取较早一次，也可取较晚一次或跳过当天。不存在的钟点跳过。每日任务默认迟到超过 5 分钟就跳过本次，MaxLateness 设为 null 则允许迟到执行。通知默认并发 4 路，不保证顺序；notificationConcurrency 控制读取器数，不保证超时后仍在运行的回调与下一条串行。异步回调优先。桌面入口缓存 256 条，满时丢弃新通知，不让定时任务等空位。已入队的通知在停机时尝试排空；回调应响应停止令牌。通知不持久化，回调失败只记录日志，不自动重放。", """
            var options = new DailyWorkOptions {
                TimeZone = TimeZoneInfo.Local,
                AmbiguousTime = AmbiguousTimePolicy.Later,
                MaxLateness = TimeSpan.FromMinutes(2),
                OnFailure = failure => logger.LogError(failure.Error, "日报 {Due} 失败", failure.ScheduledAt),
                OnSkipped = skip => logger.LogWarning("日报 {Due} 已过期，未执行", skip.ScheduledAt)
            };
            Task plan = scheduler.ScheduleDailyAsync(new TimeOnly(8, 0), WriteReportAsync, stop.Token, options);
            """),
        new("3. 等单次结果；保留每日计划以便取消", "每个可独立取消的计划使用自己的 CancellationTokenSource。等待到点时取消，不再调用委托；运行中取消，需要委托协作响应，不会撤销已经写入的文件。每日计划不要在页面初始化中直接 await，应保存 Task 和令牌源，在停用时取消并观察结果。", """
            await jobs.WriteOnceAsync(path, DateTimeOffset.Now.AddMinutes(10), userToken);

            using var stop = new CancellationTokenSource();
            Task dailyPlan = jobs.WriteDailyAsync(path, stop.Token);

            // 实际页面中，在“停用每日汇总”命令中执行以下操作。
            stop.Cancel();
            try { await dailyPlan; }
            catch (OperationCanceledException) when (dailyPlan.IsCanceled) { }
            """),
        new("4. 区分计划期限与每轮执行期限", "stop.CancelAfter 从调用时就开始计时，包含等到点的时间，会取消整个计划。RunTimeout 则在每轮工作开始前启动，不包含等待和通知；请把传入的令牌传给实际 I/O。示例中若写入响应运行期限而超时，本次失败，默认仍安排下一天。", """
            Task plan = scheduler.ScheduleDailyAsync(new TimeOnly(8, 0),
                token => File.WriteAllTextAsync(path, "每日汇总", token), stop.Token,
                new DailyWorkOptions { RunTimeout = TimeSpan.FromSeconds(30) });
            """),
        new("三、排查｜通知卡在哪一步？", "schedule.notifications.queue_wait 统计从尝试写入通道到 reader 取走通知的毫秒数，含等待写入空位；schedule.notifications.slot_wait 单独统计 reader 等待执行槽的毫秒数。默认通知达到期限立即冷却；注册时传 openCircuitOnNotificationTimeout: false 后，调度器的通知超时仍会记录错误，但不触发冷却、不累计普通失败。熔断按委托对象而非方法名共享；新建不同的 lambda 委托不会继承上一个委托的失败历史。"),
        new("计划为什么晚了？", "按 Meter 的 scheduler.instance 区分实例。schedule.pending 是等待项数量，不含正在执行的工作；许多未来计划也会使它升高。schedule.lateness 是准备执行时相对 Due 的毫秒偏差，不是业务耗时。结合 schedule.skipped、schedule.failed、schedule.read.retries 区分跳过、失败与读取异常。通知的两个等待直方图不包含回调执行时间，dropped 不增长也不是送达回执。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
