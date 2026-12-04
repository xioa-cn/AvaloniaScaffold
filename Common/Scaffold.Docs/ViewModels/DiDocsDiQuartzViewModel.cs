using System.ComponentModel;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quartz;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service]
[Description("Quartz：子模块任务调度")]
[PageRouter<Control, DiDocsPage>(Target = "QuartzDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DiDocsDiQuartzViewModel))]
public partial class DiDocsDiQuartzViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    public string PageTitle => "依赖注入文档";
    public string Breadcrumb => "开发文档  /  容器";
    public string Title => "Quartz：子模块任务调度";
    public string Summary { get; private set; } = "从一次按钮点击开始：让子模块每隔两秒写一条日志，共写三条。看懂这条计划后，再把它改成每个工作日早上八点运行。无需提前学会 Cron。";
    public IReadOnlyList<DocsSection> Sections { get; }

    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsDiQuartzViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DiDocsDiQuartzViewModel(ISchedulerFactory factory) {
        Sections = [
            new("先看需求：按一次按钮，为什么会有三条日志？", "假设在 10:00:00 点击演示按钮。我们希望现在写一条‘心跳’，两秒后再写一条，再过两秒写最后一条。按钮只负责登记这个安排，登记完就能返回；不需要在页面里写循环、等待四秒或连续点击三次。时间到了，由 Quartz 调用写日志的代码。下面先跑通这个例子，再把‘写心跳’换成自己的业务。"),
            new("什么时候值得用 Quartz？", "如果用户点击‘导出’就要尽快生成一个文件，用后台队列即可。如果只是‘明天八点提醒我’或‘每天八点执行’，脚手架的 IScheduledTimeWork 更直接。如果需求变成‘仅周一至周五执行，用户可以暂停，以后还要修改执行时间’，就适合把工作内容与时间规则分开，用 Quartz 管理。它不是另一个一直在线的进程：这个桌面应用退出后，应用里的 Quartz 不会在关机期间替你执行。"),
            new("对照心跳例子认识四个名字", """
                1. Job 是工作代码：DocsHeartbeatJob.Execute 每被调用一次，只写一条日志。
                2. JobDetail 是登记给调度器的一份工作定义：选用哪个 Job 类型、这份工作叫什么；Build 不会调用 Execute。
                3. Trigger 是时间规则：从现在开始、间隔两秒、重复两次。
                4. Scheduler 是调度器：接收工作定义和时间规则，到点后安排执行。

                想从每两秒改成每十秒，改 Trigger；想从写日志改成生成报表，改 Job。
                """),
            new("根容器管生命周期，子模块只管自己的计划", "桌面入口已经按下面的顺序注册。Host 统一启动和关闭 Quartz，模块通过构造函数注入 ISchedulerFactory，再异步取得同一个调度器。不要在模块里再次注册 Quartz，也不要在退出页面时关闭调度器。Job 由根容器的执行作用域创建：可以注入 ILogger 等根服务，不能直接注入只注册在模块子容器中的服务或页面。", """
                // services 是 Host 根容器的服务集合。这段写在桌面启动入口，不在子模块里重复调用。
                services.AddScaffoldQuartz() // 注册调度器工厂及随 Host 启停的服务；不传配置委托，表示此处不预先登记业务任务。
                        .AddSharedService(); // 汇集前面登记的共享服务，让子模块能注入根容器的同一个工厂。
                """),
            new("子模块从哪里拿到 factory？", "下面是最小的构造注入示意。把参数加到由模块容器创建的 ViewModel 或服务的构造函数中，不要自己 new 这个 ViewModel。ISchedulerFactory 是取得调度器的入口；await GetScheduler() 拿到 Host 管理的实例，不是每点一次就新建一套。本文的 Demo 按钮也用这种方式。模块不需要手动调用 Start 或 Shutdown，否则会影响其他模块的计划。", """
                using Quartz; // ISchedulerFactory 和 JobKey 都在这个命名空间。

                // factory 是模块容器创建 ReportPlans 时传入的共享工厂，不需要调用者手动创建。
                public sealed class ReportPlans(ISchedulerFactory factory) {
                    // 无需传参：本例固定查询心跳任务。异步返回 true 或 false，不会启动任务。
                    public async Task<bool> HasHeartbeatAsync() {
                        var scheduler = await factory.GetScheduler();     // 取得 Host 管理的默认调度器。
                        var key = new JobKey("heartbeat", "Scaffold.Docs"); // 第一个参数是任务名，第二个是组名；两者都要与登记时一致。
                        return await scheduler.Exists(key); // 查询这个键的任务定义是否存在，不是查询它此刻是否正在执行。
                    }
                }
                """),
            new("Demo 1：写一个可以观察的 Job", "在模块中定义公开的 IJob。它不操作窗口，只在每次触发时写一条信息日志。实际任务若涉及 I/O，请把 Execute 的取消令牌传给 I/O 方法。", """
                using Microsoft.Extensions.Logging; // 提供 ILogger<T> 和 LogInformation。
                using Quartz;                       // 提供 IJob 和本次执行的上下文类型。

                // 实现 IJob 后，Quartz 才能把这个类作为任务执行。logger 由容器注入，日志类别取自 DocsHeartbeatJob。
                public sealed class DocsHeartbeatJob(ILogger<DocsHeartbeatJob> logger) : IJob {
                    // 每触发一次，Quartz 就调用一次 Execute。context 描述本轮执行；cancellationToken 用于接收取消请求。
                    // default 是调用方不传令牌时的默认值，不是超时时长。
                    public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) {
                        cancellationToken.ThrowIfCancellationRequested(); // 若已请求取消，就抛出取消异常，不再写这条心跳。
                        logger.LogInformation(
                            "Quartz Demo：{Job} 心跳于 {Time}", // 日志模板：两个占位符按顺序使用后面的两个值。
                            context.JobDetail.Key,              // 填入 {Job}：本次执行的任务键（组名和任务名）。
                            DateTimeOffset.Now);                // 填入 {Time}：实际写日志时的本地时间，不是预定触发时间。
                        return ValueTask.CompletedTask; // 本例没有异步 I/O，日志已写出，可以告诉 Quartz 本轮工作已结束。
                    }
                }
                """),
            new("读懂 Execute 的三个细节", "logger 是创建 Job 时由根容器提供的；context 是 Quartz 每次触发时传入的，context.JobDetail.Key 可以告诉你本次是哪份计划；cancellationToken 属于本次执行，写文件、请求接口时要继续向下传。例子只同步记日志，所以直接返回 ValueTask.CompletedTask。真正的异步工作要在 Execute 中 await 完成，不要启动一个没人等待的 Task 就返回，否则调度器看到的是‘本轮已结束’。"),
            new("Demo 2：在子模块的命令里登记并运行", "factory 是模块构造函数注入的 ISchedulerFactory。点击按钮后，在应用信息日志中搜索“Quartz Demo”：正常运行时会看到三条心跳。WithRepeatCount(2) 是在首次之外再重复两次，不是总共两次。ScheduleJob 完成只代表登记成功，不代表工作已执行完。固定组名和键防止运行期间重复点击创建第二份计划。", """
                // factory 是子模块构造函数注入的 ISchedulerFactory；GetScheduler() 取得 Host 管理的调度器。
                var scheduler = await factory.GetScheduler();

                // 第一个参数是任务名，第二个是组名。Quartz 用“组名 + 任务名”定位任务，后续暂停或删除也用这个 key。
                var key = new JobKey("heartbeat", "Scaffold.Docs");
                var job = JobBuilder.Create<DocsHeartbeatJob>() // 泛型参数指定到点时执行哪个 IJob 类。
                    .WithIdentity(key)                         // 用刚才的 key 标识这份任务定义。
                    .Build();                                  // 生成任务定义；此时不会调用 Execute。

                var trigger = TriggerBuilder.Create()          // 开始定义触发器，也就是“什么时候执行”。
                    .WithIdentity("heartbeat-tick", key.Group) // 第一个参数是触发器自己的名字；第二个取任务的组名 Scaffold.Docs。
                    .ForJob(key)                               // 指定触发时执行哪个任务。仅仅使用相同的组名并不会绑定任务。
                    .StartNow()                                // 登记后即可首次触发，不必先等两秒。
                    .WithSimpleSchedule(schedule => schedule   // 配置固定间隔规则；schedule 是 Quartz 提供的规则构建器。
                        .WithInterval(TimeSpan.FromSeconds(2)) // FromSeconds(2) 表示两秒；WithInterval 把它设为相邻两次计划触发的间隔。
                        .WithRepeatCount(2))                   // 首次之外再重复两次，总共三次，预计在第 0、2、4 秒触发。
                    .Build();                                  // 生成触发器定义；此时还没有交给调度器。

                // 第一个参数 job 指定“做什么”，第二个参数 trigger 指定“何时做”。await 等待登记完成，不是等待三次心跳执行完。
                await scheduler.ScheduleJob(job, trigger);
                """) { DemoCommand = new AsyncRelayCommand(async () => {
                    try {
                        var scheduler = await factory.GetScheduler();
                        var key = new JobKey("heartbeat", "Scaffold.Docs");
                        var job = JobBuilder.Create<DocsHeartbeatJob>().WithIdentity(key).Build();
                        var trigger = TriggerBuilder.Create().WithIdentity("heartbeat-tick", key.Group).ForJob(key).StartNow()
                            .WithSimpleSchedule(schedule => schedule.WithInterval(TimeSpan.FromSeconds(2)).WithRepeatCount(2)).Build();
                        await scheduler.ScheduleJob(job, trigger);
                        Summary = "心跳计划已登记；请在应用的信息日志中搜索“Quartz Demo”查看执行时间。";
                    } catch (ObjectAlreadyExistsException) {
                        Summary = "上一轮心跳尚未结束，没有重复登记。";
                    } catch (Exception error) {
                        Summary = $"登记心跳失败：{error.Message}";
                    }
                    OnPropertyChanged(nameof(Summary));
                }) },
            new("点击后怎么看结果？", "只打开页面，不会写心跳。点击上面的‘运行 Demo’，页面提示‘已登记’表示调度器接受了计划；真正执行的证据是应用 Information 级别日志中的‘Quartz Demo’。假设首次执行时间约为 10:00:00，后面两条大约在 10:00:02 和 10:00:04；这是预期时间线，不是毫秒级保证。想检验自己是否理解：把 WithRepeatCount(2) 改成 1，保留 StartNow，预期是两条日志，不是一条。"),
            new("为什么工作和触发器分别起名？", "JobKey 由名称和组组成；这里是名称 heartbeat、组 Scaffold.Docs。Trigger 也有自己的名称 heartbeat-tick。WithIdentity 给各自起名，ForJob(key) 把这条时间规则指向那份工作。组名用模块名，避免销售模块和设备模块恰好都叫 heartbeat。不要为防报错每次都换随机键：两次点击会变成两份独立计划。本例保留固定键，捕获重复登记异常；最后一次触发结束后，没有其他触发器的这份非持久作业会被移除。"),
            new("练习一：只执行一次，还是隔一段时间执行？", "要在十分钟后只提醒一次，不需要 Cron。下面沿用 Demo 中的 key 和 job，把原来的 trigger 替换掉，在新的登记中运行；不要给正在运行的同名 Job 再次调用 ScheduleJob(job, trigger)。StartAt 指定首次时刻，没有重复规则就只触发一次。反过来，设备巡检若要求每十分钟持续运行，可把 Demo 的间隔改成 TimeSpan.FromMinutes(10)，并用 RepeatForever() 取代 WithRepeatCount(2)。", """
                // 接在 Demo 2 创建 job 之后，用以下代码替换原来的触发器和登记调用。
                var remindAt = DateTimeOffset.UtcNow.AddMinutes(10); // 以现在的 UTC 时间为基准，加 10 分钟，算出首次提醒时刻。
                var trigger = TriggerBuilder.Create()               // 开始定义一条新的触发规则。
                    .WithIdentity("remind-once", key.Group)         // 触发器名为 remind-once，组名沿用任务所在的组。
                    .ForJob(key)                                    // 绑定到 key 指定的任务，而不是新建一个任务。
                    .StartAt(remindAt)                              // 从指定时刻开始；不添加重复规则，因此只触发一次。
                    .Build();                                       // 生成可登记的触发器定义。
                await scheduler.ScheduleJob(job, trigger);          // 将已有的任务定义和新触发器一起登记，不会在这里等十分钟。
                """),
            new("练习二：读懂工作日八点的 Cron", "固定间隔回答‘隔多久’，Cron 回答‘日历上哪些时刻’。从左往右读 0 0 8 ? * MON-FRI：秒为 0、分为 0、小时为 8；日期用 ? 表示不指定哪一天，因为这里用最后一栏的星期来选；月份 * 表示每月；MON-FRI 表示周一至周五。它不识别法定假日和调休。不要直接复制只有五栏的 Linux crontab。先问清业务要哪里的八点：示例取 UTC，若要求部署机器所在地的八点，可明确使用 TimeZoneInfo.Local。", """
                // 与上个练习一样，沿用 Demo 2 的 job 和 key，只替换时间规则。
                var trigger = TriggerBuilder.Create()             // 开始定义工作日上午的触发器。
                    .WithIdentity("weekday-morning", key.Group)   // 第一个参数是触发器名，第二个是组名。
                    .ForJob(key)                                  // 到点时执行这个 JobKey 对应的任务。
                    .WithCronSchedule(
                        "0 0 8 ? * MON-FRI", // 秒=0，分=0，时=8；日期不指定，每月，星期一至五。
                        cron => cron.InTimeZone(TimeZoneInfo.Utc)) // cron 是规则构建器；用 UTC 解释表达式中的八点。
                    .Build();                                     // 生成触发器，但还没有开始调度。
                await scheduler.ScheduleJob(job, trigger);        // 登记任务和触发器，之后由调度器在符合规则的时刻执行。
                """),
            new("怎样从心跳换成真实报表？", "先保留两秒一次、总共三次的测试规则，只把 Job 的日志换成调用报表服务，并把该服务注册到根容器。先验证收到了正确的业务结果，再换工作日 Cron；这样不必等到第二天才发现构造函数解析失败。生成报表耗时若可能超过触发间隔，又不能允许同一份计划重叠，可给 Job 类标注 [DisallowConcurrentExecution]。它按 JobKey 限制重叠，不会把同一类型但不同键的所有报表强行串行化。"),
            new("错过八点和八点执行失败，是两件事", "如果应用仍有这条计划，但调度器没能及时触发，这是错过触发时间（misfire）；如果 Execute 已经开始、生成报表时数据库报错，这是业务执行失败。前者要决定迟到后是补一次还是等下一个工作日，后者才涉及记录失败和业务重试。比如开工提醒过了时刻就没意义，可在 Cron 配置里选择跳过错过的触发。该配置不是重试策略，也不会找回进程退出时丢失的内存计划。", """
                // 替换上个练习的 WithCronSchedule 调用，保留前面的 ForJob 和后面的 Build。
                .WithCronSchedule(
                    "0 0 8 ? * MON-FRI", // 依次为秒、分、时、日期、月、星期：每月周一至周五 08:00:00。
                    cron => cron         // 第二个参数是配置委托，cron 是当前 Cron 规则的构建器。
                        .InTimeZone(TimeZoneInfo.Utc) // 按 UTC 判断何时到八点，而不是按机器的本地时区。
                        .WithMisfireInstruction(CronTriggerMisfireInstruction.DoNothing)) // 被判定为错过触发时不补跑，等下个符合规则的时刻。
                """),
            new("离开页面后还会执行吗？", "会。计划属于调度器，不属于登记它的页面。用模块名作为组名，按 JobKey 管理自己的计划；删除计划阻止后续触发，不会撤销已经执行的工作。当前脚手架默认使用内存存储，应用重启后动态登记的计划不会保留；需要跨重启恢复时，应配置持久化存储或在启动时重新登记。", """
                // 下面三行分别放在“暂停”“恢复”“删除”命令中，不是一次点击后连续执行。key 是登记时使用的 JobKey。
                await scheduler.PauseJob(key);  // 暂停此任务关联的触发器，保留计划；不强制中断已开始的执行。
                await scheduler.ResumeJob(key); // 恢复此任务的触发器；暂停期间错过的时刻按触发器的 misfire 策略处理。
                await scheduler.DeleteJob(key); // 删除任务和关联触发器；若以后要再次运行，需重新登记，不能用 ResumeJob 恢复。
                """),
            new("没有按预期执行，先查哪一层？", """
                1. 页面就提示登记失败：先看提示内容，用原来的组名与名称核对键，不要直接改随机数。
                2. 页面说已登记却没看到心跳：确认看的是应用的 Information 日志而非页面正文，搜索‘Quartz Demo’；再看 Host 是否已启动、Job 的构造依赖是否能解析。
                3. 心跳正常但日报时间不对：检查 Cron 的秒位、星期和时区。
                4. 重启后查不到计划：当前是内存存储，需要重新登记。

                排查时先用三次心跳验证执行链，再逐项换回自己的 Job 和触发条件。
                """)
        ];
    }

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}

public sealed class DocsHeartbeatJob(ILogger<DocsHeartbeatJob> logger) : IJob {
    public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogInformation("Quartz Demo：{Job} 心跳于 {Time}", context.JobDetail.Key, DateTimeOffset.Now);
        return ValueTask.CompletedTask;
    }
}