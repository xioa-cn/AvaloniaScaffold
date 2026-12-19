using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Background;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Navigation;
using Scaffold.TaskManagementCenter;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("单次、每日、间隔与 Cron")]
[PageRouter<Control, DiDocsPage>(Target = "TaskCenterDocsSchedule", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(TaskCenterDocsScheduleViewModel))]
public partial class TaskCenterDocsScheduleViewModel : TaskCenterArticle {
    public override string Title => "单次、每日、间隔与 Cron";
    public override IReadOnlyList<DocsSection> Sections { get; }

    [ScaffoldConstructor(ServiceKeyed = nameof(TaskCenterDocsScheduleViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public TaskCenterDocsScheduleViewModel(ITaskManagementCenter center)
        : base("使用同一个 ReadOnceAsync 方法，分别安排立即执行、指定时刻、每天、固定间隔和工作日采集。先试一次过期任务。") {
        Sections = [
            new("运行 Demo，看看过期两分钟的命令会怎样", "先说明示例变量：center 的类型是 ITaskManagementCenter，由本页 Docs ViewModel 的构造函数通过依赖注入获得。它是任务中心接口，具体实现由 AddTaskManagementCenter() 注册。stop 是页面提供的 CancellationToken。假设工位提醒只有五秒有效期。演示故意把执行时间设在两分钟前，顶部应显示“任务 Skipped，实际执行 0 次”。这表示调度器按规则跳过了这次提醒。把容限改成三分钟后再运行自己的代码，就会执行一次。",
                """
                var schedule = new TaskSchedule.Once(
                    DateTimeOffset.UtcNow.AddMinutes(-2),
                    new OnceWorkOptions(MaxLateness: TimeSpan.FromSeconds(5)));
                var handle = await center.ScheduleAsync("Docs.TaskCenter.Late", schedule,
                    token => Task.Delay(100, token), stop);

                var result = await handle.Completion;
                return $"任务 {result.State}，实际执行 {result.RunCount} 次。";
                """) { DemoCommand = Demo(async stop => {
                var schedule = new TaskSchedule.Once(
                    DateTimeOffset.UtcNow.AddMinutes(-2),
                    new OnceWorkOptions(MaxLateness: TimeSpan.FromSeconds(5)));
                var handle = await center.ScheduleAsync("Docs.TaskCenter.Late", schedule,
                    token => Task.Delay(100, token), stop);

                var result = await handle.Completion;
                return $"任务 {result.State}，实际执行 {result.RunCount} 次。";
            }) },

            new("先按现场需求选规则", """
                操作员点击“导出”后尽快做一次，选 Background。要求十分钟后只做一次，选 Once。要求按每天的钟点交班，选 Daily。要求从某个时刻开始每隔几秒采集，选 Interval。要求每周一至周五、每月某一天等日历条件，选 Cron。

                先新建 Sampling.cs 并复制下面的完整类。后面的五种规则是独立练习，每次只替换 Sampling.StartAsync 最后的两行。在已注入 center 的异步方法里用 var handle = await Sampling.StartAsync(center); 登记。练习下一种规则前，先调用 handle.Cancel() 并等待 await handle.Completion，避免同一个 ID 被占用。
                """,
                """
                using Scaffold.DependencyInjection.Background;
                using Scaffold.TaskManagementCenter;

                public static class Sampling {
                    public static Task<ITaskHandle> StartAsync(
                        ITaskManagementCenter center, CancellationToken stop = default) {
                        // 这里是每次执行的业务。不要再套一个无限循环。
                        static Task ReadOnceAsync(CancellationToken token) =>
                            Task.Delay(100, token);

                        // 下面每个示例只替换这两行。
                        var rule = new TaskSchedule.Background();
                        return center.ScheduleAsync("Line01.Read", rule, ReadOnceAsync, stop);
                    }
                }
                """),

            new("一、Background，立即排队一次", """
                工位按下按钮时希望尽快保存检测结果。队列依次取 High、Normal、Low，同级按入队顺序处理。High 只改变等待顺序，已经运行的工作不会被抢占。

                当前实现有一个消费者，默认最多等待 1024 项。满了会在登记时抛出 InvalidOperationException。一个长期不返回的循环会挡住后面的任务。不要在这个队列的回调里等待同一队列中新任务的 Completion。
                """,
                """
                var rule = new TaskSchedule.Background(WorkPriority.High);
                return center.ScheduleAsync("Line01.Read", rule, ReadOnceAsync, stop);
                """),

            new("二、Once，到指定时刻执行一次", """
                At 是 DateTimeOffset，包含日期、时间和 UTC 偏移。下面从登记时开始往后推十分钟。若应用运行中因休眠晚了两分钟，MaxLateness 会阻止补读。省略 MaxLateness 时，已经到期的单次计划会尽快执行。

                RunTimeout 从工作开始时计算，在等候执行的十分钟里不会倒计时。仅单轮到期时，业务抛出取消异常会记录超时失败。若业务自行处理后正常返回，中心会更新 LastSucceededAt。整条计划被取消时不会更新成功时间。
                """,
                """
                var rule = new TaskSchedule.Once(
                    DateTimeOffset.Now.AddMinutes(10),
                    new OnceWorkOptions(MaxLateness: TimeSpan.FromMinutes(1)) {
                        RunTimeout = TimeSpan.FromSeconds(5)
                    });
                return center.ScheduleAsync("Line01.Read", rule, ReadOnceAsync, stop);
                """),

            new("三、Daily，每天早上八点执行", """
                TimeOnly 只描述一天中的钟点。今天已经过了八点才登记，首次通常在明天八点。TimeZone 决定用哪里的钟。这里明确选运行设备的本地时区。按固定的 UTC 时刻执行可改用 TimeZoneInfo.Utc。

                当夏令时切换导致指定钟点不存在时，默认顺延到跳时区间后的首个有效时刻。若业务要求跳过该 occurrence，可设置 InvalidTime = InvalidTimePolicy.Skip，跳过会增加 SkippedCount 并发送 OnSkipped 通知。遇到回拨重复钟点，Earlier 选先到的一次，也可用 Later 或 Skip。每日默认迟到超过五分钟跳过这一轮，下一天仍然有效。
                """,
                """
                var rule = new TaskSchedule.Daily(new TimeOnly(8, 0), new DailyWorkOptions {
                    TimeZone = TimeZoneInfo.Local,
                    AmbiguousTime = AmbiguousTimePolicy.Earlier,
                    InvalidTime = InvalidTimePolicy.NextValidTime,
                    MaxLateness = TimeSpan.FromMinutes(5),
                    RunTimeout = TimeSpan.FromSeconds(10),
                    StopOnFailure = false,
                    OnSkipped = item => System.Diagnostics.Debug.WriteLine(
                        $"跳过 {item.ScheduledAt}，检查时已经是 {item.ObservedAt}"),
                    OnFailure = item => System.Diagnostics.Debug.WriteLine(item.Error.Message)
                });
                return center.ScheduleAsync("Line01.Read", rule, ReadOnceAsync, stop);
                """),

            new("每日计划为什么没有进入失败状态", "StopOnFailure 默认为 false。今天网络断开时本轮失败，中心增加 FailureCount，保留 LastError，并重新等待明天。设为 true 才会在失败后结束计划。OnFailure 和 OnSkipped 属于单独分发的通知，可能晚于业务完成。桌面默认通知缓冲满时会丢弃新通知，重要的工单结果应当由业务代码可靠保存。"),

            new("四、Interval，每五秒触发，共三次", """
                假设在 10:00:00 登记，下方把 StartAt 设为十秒后。计划触发时间约为 10:00:10、10:00:15、10:00:20。省略 StartAt 表示尽快首次触发，省略 Count 表示持续重复。Count 必须大于零，Every 至少一毫秒。

                Interval 使用 Quartz 的时间表。若采集耗时七秒，下一次可能推迟。中心禁止同一 JobKey 重入，但两个不同 ID 仍可能同时访问同一设备。精确运动控制应交给设备控制器，普通桌面调度无法保证硬实时。
                """,
                """
                var rule = new TaskSchedule.Interval(
                    Every: TimeSpan.FromSeconds(5),
                    Count: 3,
                    StartAt: DateTimeOffset.Now.AddSeconds(10),
                    StopOnFailure: true);
                return center.ScheduleAsync("Line01.Read", rule, ReadOnceAsync, stop);
                """),

            new("五、Cron，每周一至周五早上八点", """
                这里使用 Quartz 常用的六字段表达式。按空格依次读，第一位 0 是秒，第二位 0 是分，第三位 8 是小时，第四位 ? 表示不限定每月几号，第五位 * 表示每月，第六位 MON-FRI 表示周一至周五。它不会自动识别节假日或调休。

                中心为 Cron 配置了 DoNothing。Quartz 判定发生错过触发时，会等待下一个匹配点。已经进入业务方法后抛出的异常由 StopOnFailure 控制，两种情况的处理不同。
                """,
                """
                var rule = new TaskSchedule.Cron(
                    Expression: "0 0 8 ? * MON-FRI",
                    TimeZone: TimeZoneInfo.Local,
                    StopOnFailure: false);
                return center.ScheduleAsync("Line01.Read", rule, ReadOnceAsync, stop);
                """),

            new("通信错误可以有限重试", """
                TaskRetryPolicy 的 MaxRetries 不包括首次调用。下方最多调用三次，等待间隔为 100、200 毫秒，之后受 500 毫秒上限约束。省略 MaxDelay 时每次使用固定 Delay。只重试 IOException、SocketException 和业务抛出的 TimeoutException。

                重试次数记入 RetryCount，只有实际开始额外调用时才增加。一次计划轮次最终仍只记一次 RunCount 和一次失败。RunTimeout 覆盖本轮全部调用和退避等待。计划取消、RunTimeout 到期以及 Quartz 原生 JobExecutionException 指令不会被中心重试策略截获。

                只对可以安全重复的操作开启重试。读设备通常适合，写命令或递增计数要先确认设备支持去重，否则超时后重试可能把同一命令执行两次。连续失败停止策略是另一层控制，成功一轮后连续失败计数清零。
                """,
                """
                var rule = new TaskSchedule.Interval(TimeSpan.FromSeconds(5)) {
                    RunTimeout = TimeSpan.FromSeconds(3),
                    Retry = new TaskRetryPolicy(
                        MaxRetries: 2,
                        Delay: TimeSpan.FromMilliseconds(100),
                        MaxDelay: TimeSpan.FromMilliseconds(500)),
                    MaxConsecutiveFailures = 3
                };
                var handle = await center.ScheduleAsync("Line01.Read", rule, ReadOnceAsync, stop);
                """),

            new("不等到明天也能验证规则", "把上一段中的 Expression 换成下面任意一条，在 ReadOnceAsync 里打断点，对照当前时间。练习时最方便的是每十秒一次，验证后记得调用句柄的 Cancel。若需要从点击时起立刻执行再每十秒一次，选 Interval。Cron 的秒位跟随钟表刻度。",
                """
                // 每分钟的第 0、10、20、30、40、50 秒
                "0/10 * * * * ?"

                // 每天 08:30 和 20:30
                "0 30 8,20 * * ?"

                // 每月 1 日 08:00
                "0 0 8 1 * ?"
                """),

            new("把持续采集限制在一分钟内", "将下面的方法添加到业务服务。令牌源活到计划真正结束。提前离开 using 作用域会释放计时器，之后就不能指望它按时取消。这里只等待一个限时练习，长期运行的模块应保存句柄，由停止命令或模块关闭流程收尾。",
                """
                public static async Task<TaskSnapshot> TrySamplingAsync(
                    ITaskManagementCenter center) {
                    using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(1));
                    var handle = await center.ScheduleAsync(
                        "Practice.PLC01",
                        new TaskSchedule.Interval(TimeSpan.FromSeconds(5)),
                        token => Task.Delay(100, token),
                        stop.Token);
                    return await handle.Completion;
                }
                """)
        ];
    }
}
