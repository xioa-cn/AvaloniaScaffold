using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Navigation;
using Scaffold.TaskManagementCenter;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("执行原理与 Quartz 作业")]
[PageRouter<Control, DiDocsPage>(Target = "TaskCenterDocsInternals", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(TaskCenterDocsInternalsViewModel))]
public partial class TaskCenterDocsInternalsViewModel : TaskCenterArticle {
    public override string Title => "执行原理与 Quartz 作业";
    public override IReadOnlyList<DocsSection> Sections { get; }

    [ScaffoldConstructor(ServiceKeyed = nameof(TaskCenterDocsInternalsViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public TaskCenterDocsInternalsViewModel(ITaskManagementCenter center)
        : base("跟踪一条计划从模块登记、到点执行到释放的全过程。最后把一个现有的 Quartz 作业接进来，检查作用域和重复执行行为。") {
        Sections = [
            new("运行 Demo，追踪三个采集周期", "先说明示例变量：center 的类型是 ITaskManagementCenter，由本页 Docs ViewModel 的构造函数通过依赖注入获得。它是任务中心接口，具体实现由 AddTaskManagementCenter() 注册。stop 是页面提供的 CancellationToken。按钮登记一个总共三轮的 Quartz 计划。每轮模拟 100 毫秒通信，间隔一秒。顶部通常在两秒多后显示 Succeeded、执行 3 次、失败 0 次。想看清每一步，可以先在下方提到的三个位置打断点，再点击按钮。",
                """
                var handle = await center.ScheduleAsync(
                    "Docs.TaskCenter.Pulse",
                    new TaskSchedule.Interval(TimeSpan.FromSeconds(1), Count: 3),
                    token => Task.Delay(100, token), stop);
                var final = await handle.Completion;
                return $"Quartz 计划 {final.State}，触发工作 {final.RunCount} 次，失败 {final.FailureCount} 次。";
                """) { DemoCommand = Demo(async stop => {
                var handle = await center.ScheduleAsync(
                    "Docs.TaskCenter.Pulse",
                    new TaskSchedule.Interval(TimeSpan.FromSeconds(1), Count: 3),
                    token => Task.Delay(100, token), stop);
                var final = await handle.Completion;
                return $"Quartz 计划 {final.State}，触发工作 {final.RunCount} 次，失败 {final.FailureCount} 次。";
            }) },

            new("从登记入口跟到每轮业务", """
                在 Common/Scaffold.TaskManagementCenter 中先打开 ITaskManagementCenter.cs，查看 ScheduleAsync、调度规则、句柄和快照。TaskManagementExtensions.cs 注册共享服务，TaskManagementCenter.cs 选择执行器并观察整条计划的结果。

                Core/TaskRegistry.cs 管理活动 ID、模块启停和容量。Executors 目录下的三个执行器负责提交计划。Core/ManagedTask.cs 负责业务执行和收尾，ManagedTask.Control.cs 处理等待、暂停与恢复。

                建议依次在 TaskManagementCenter.RegisterAsync、ManagedTask.InvokeAsync 中调用 work 的位置、ManagedTask.FinishAsync 打断点。运行上面的三轮示例时，正常会依次停在登记一次、业务执行三次、最终清理一次。后面的源码节选用于对照阅读，不要把它们粘贴到业务模块中。
                """),

            new("一、容器怎样让多个模块管理同一份计划", """
                AddTaskManagementCenter 会构造一份服务描述，解析 ITaskManagementCenter 时返回同一个 TaskManagementCenter 单例。ConfigureSharedServices 把这份描述加入共享注册表。AddSharedService 封存注册后，模块子容器拿到根容器解析的对象。Host 还把同一个中心当作托管服务，以便退出时通知它收尾。

                这解释了为什么不同模块不能同时登记两个同名活动计划。若一个模块用 Docs.Read，另一个模块也用 Docs.Read，第二次会被拒绝。可以用 Production.Line01.Read 和 Quality.Line01.Read 表示不同业务。若两份工作访问同一台设备，给两条计划指定相同的 MutexKey 即可串行访问。
                """),

            new("二、先占用 ID，再提交到执行器", "TaskRegistry.Reserve 在同一把锁内检查模块入口、重复 ID 和容量，然后把句柄放入活动表。即使两处登记之前都用 Find 查过，也只有一处能占用同一个 ID。退出锁后再调用执行器，立即触发的 Quartz 作业此时已经能找到对应句柄。",
                """
                schedule = ScheduledTaskExecutor.Normalize(schedule);
                var (entry, notifications) = _registry.Reserve(id, schedule, work, cancellationToken);
                // 执行器拒绝时同样归还占位，但不把登记失败的请求写入完成历史。
                var accepted = false;
                void Remove() => _registry.Release(entry, notifications, accepted);
                """),

            new("三、一次登记如何走向三个执行器", """
                RegisterAsync 将 Background 交给 BackgroundTaskExecutor，将 Once 和 Daily 交给 ScheduledTaskExecutor，将 Interval 和 Cron 交给 QuartzTaskExecutor。每个分支都提供一个代表整条计划的 Task。

                后台队列和定点队列的方法直接交回完成任务。Quartz 要先等待 ScheduleJob 登记成功，再取得用于等待整个计划的任务。ObserveAsync 在后台观察最终结果，调用者此时已经能用返回的句柄查询或取消。如果某个分支登记失败，异常处理会撤销占用的 ID，再把错误交给调用方。
                """,
                """
                Task lifetime = schedule switch {
                    TaskSchedule.Background rule => _background.Register(entry, rule),
                    TaskSchedule.Once or TaskSchedule.Daily => _scheduled.Register(entry, schedule, notifications),
                    TaskSchedule.Cron or TaskSchedule.Interval => await _quartz.RegisterAsync(entry).ConfigureAwait(false),
                    _ => throw new ArgumentOutOfRangeException(nameof(schedule))
                };
                accepted = true;
                TaskLog.Registered(logger, id, schedule);
                _ = ObserveAsync(entry, lifetime, Remove);
                return entry;
                """),

            new("四、后台和定点任务由谁唤醒", """
                在 Common/Scaffold.DependencyInjection/Background 中，BackgroundWorkQueue 把待执行项放进对应优先级的链表。后台消费者 BackgroundWork 依次取出工作，创建关联令牌，等待本轮委托返回。等待中的任务被取消时可以直接从队列移除。

                ScheduledTimeQueue 按到期时间组织计划。ScheduledTimeWork 取走到期项，检查是否迟到并分发工作。通过中心登记时，五种计划都由 ManagedTask 管理单轮超时。直接调用定点队列时，仍由队列应用超时策略。每日计划会根据指定时区和下一日的钟点重新计算。定点工作或通知回调执行期间，不能再向同一个定点调度器登记新计划。
                """),

            new("五、Quartz 如何知道要调用哪个委托", """
                QuartzTaskExecutor.RegisterAsync 创建统一的 DispatchJob。JobKey 的组固定为 Scaffold.TaskManagementCenter，名称就是传入的 ID。每次登记都有新的 RegistrationId，作为触发器名称。触发时除了按名称查找当前任务，还要核对触发器名称，避免上一份计划迟到的触发调用同名新任务。

                DisallowConcurrentExecution 根据 JobKey 限制同一计划重叠。业务方法里若自己启动另一个 Task 就立即返回，Quartz 会认为本轮结束。要让防重入生效，必须 await 实际业务。下方是分发作业的源码。
                """,
                """
                [DisallowConcurrentExecution]
                internal sealed class DispatchJob(TaskManagementCenter center) : IJob {
                    public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) {
                        var entry = center.FindRegistration(context.JobDetail.Key, context.Trigger.Key);
                        return entry?.RunQuartzAsync(context, cancellationToken) ?? ValueTask.CompletedTask;
                    }
                }
                """),

            new("六、为什么 Count 填 3 只重复 2 次", "中心的 Count 表示总次数，Quartz 的 WithRepeatCount 表示首次执行之后再重复的次数。Count 为 1 时，传给 Quartz 的重复数为 0。省略 Count 时调用 RepeatForever。Cron 分支则把表达式、时区和错过触发策略交给 Quartz。",
                """
                trigger.WithSimpleSchedule(builder => {
                    builder.WithInterval(interval.Every);
                    // Quartz 的 RepeatCount 不包括第一次执行，对外只暴露总次数。
                    if (interval.Count is { } count) builder.WithRepeatCount(count - 1);
                    else builder.RepeatForever();
                });
                """),

            new("七、运行次数和最终结果在哪里产生", """
                内置后台和定点队列通过 WorkAdmission 先申请设备，设备忙时继续取下一项。定点任务取得设备和执行名额后还会复核 MaxLateness。Quartz 等待设备时保留原生执行位置，可用 MutexTimeout 限制等待时间。

                ManagedTask.ExecuteRoundAsync 在句柄锁内调用 Monitoring/TaskMetrics.cs 的 StartRun 和 FinishRun。进入业务时记录开始时间和执行次数，退出时更新最近成功、最近失败、连续失败次数和耗时。等待设备不计入业务耗时，轮内重试和退避计入耗时。

                如果 Quartz 末次执行被否决，业务方法不会运行。TaskMonitorService 每秒取出到期的巡检记录，正常同时检查四条。查询超过五秒会请求取消，迟到的结果作废。加上尚未响应取消的查询，最多保留八条实际查询。巡检确认触发器已消失或耗尽、没有待分发和运行中的实例后，才会通知句柄跳过。

                清理时只移除本次 RegistrationId 对应的触发器。句柄最多等待三秒，超时后以 Failed 结束并把原因写入 CleanupError。底层存储忽略取消时，原清理请求仍可能继续。迟到的操作只能移除旧触发器，不能改写已归档的快照。

                Host 停机时，内置定点服务先发出取消请求，再等真实通知退出。即使某个回调超过分发期限，实际执行结束之前也会占用通知名额。Host 的停机期限耗尽时会记录仍有通知未退出的警告。

                ObserveAsync 等待计划结束。一次定点计划返回 SkippedLate 时会转换为 Skipped。Quartz 决定结果后还要清理作业，此时 Cancel 返回 false，ID 仍被占用。FinishAsync 清除工作委托并生成最终快照。TaskRegistry.Release 释放 ID、发布快照并通过 Monitoring/TaskHistory.cs 按容量保留历史，之后句柄才完成 Completion。需要对照登记和失败日志时，查看 Logging/TaskLog.cs。
                """),

            new("八、已有的 IJob 怎么接入", "已经有 Quartz 作业类时可以保留它的 Execute 方法。下面对应项目使用的 Quartz 4，返回类型是 ValueTask。把这段放入根项目可以引用的 ReportJob.cs。每次触发都要把第二个参数传给耗时操作。无须另建调度器或再登记一份触发器。",
                """
                using Microsoft.Extensions.Logging;
                using Quartz;

                public sealed class ReportJob(ILogger<ReportJob> logger) : IJob {
                    public async ValueTask Execute(IJobExecutionContext context,
                        CancellationToken cancellationToken = default) {
                        await Task.Delay(100, cancellationToken); // 换成生成报表的代码
                        logger.LogInformation("报表任务 {Id} 已完成", context.JobDetail.Key.Name);
                    }
                }
                """),

            new("在根容器注册作业类型", "在桌面启动项目的服务注册链中添加 AddScoped<ReportJob>()，放在 BuildHostAndOpenChild 之前。原有的 AddTaskManagementCenter 和 AddSharedService 各保留一次。ReportJob 的所有构造依赖也要能从根容器作用域解析。只在模块注册，或只注册 AddScoped<IJob, ReportJob>()，都无法按具体类型取得 ReportJob。",
                """
                // 示例对应 Program.cs 注册链的一部分，保留其他服务注册。
                .AddScoped<ReportJob>()
                .AddTaskManagementCenter()
                // 其余模块和共享服务配置保持原样
                """),

            new("先让报表运行两次，再改成工作日运行", "把下方代码放进能引用 ReportJob 的服务异步方法。用 ScheduleAsync<ReportJob> 后不再传入工作委托。只支持 Interval 或 Cron。若要改为工作日早上八点，把 rule 换成 new TaskSchedule.Cron(\"0 0 8 ? * MON-FRI\")，保存句柄并去掉等待整个计划结束的代码。",
                """
                var rule = new TaskSchedule.Interval(TimeSpan.FromSeconds(2), Count: 2);
                var handle = await center.ScheduleAsync<ReportJob>("Reports.Daily", rule);
                var result = await handle.Completion;
                System.Diagnostics.Debug.WriteLine($"{result.State}，执行 {result.RunCount} 次");
                """),

            new("为什么每轮都能拿到新的作用域", """
                ScheduleAsync<TJob> 在登记时检查根容器能否解析这个类型，然后把 ExecuteJobAsync<TJob> 交给中心。每次尝试都会创建异步作用域，在其中解析 TJob，等待 Execute 结束后释放。若把 TJob 注册为 Singleton，仍会复用同一个对象。

                创建作用域、解析作业或释放依赖失败时，可从快照的 ScopeError 查看原因。中心不会因为释放连接时发生 IOException 就重新下发已经执行过的指令。如果业务和释放同时失败，LastError 保留业务错误。
                """,
                """
                return RegisterAsync(id, schedule, ExecuteJobAsync<TJob>, cancellationToken);
                """),

            new("已有原生 Quartz 计划迁移前要核对什么", """
                中心管理的是自己登记的计划。直接调用 IScheduler.ScheduleJob、IBackgroundWorkQueue.EnqueueAsync 或 IScheduledTimeWork 的任务不会自动进入 GetActive。迁移时停掉原来的登记入口，避免同一份报表运行两遍。

                通过中心调用 TJob 时，context.JobDetail 对应 DispatchJob。原作业类的调度属性、触发器和 JobDataMap 不会自动搬过来。依赖这些高级配置的任务可以继续使用“容器”分组里的原生 Quartz 方式。不要直接删除中心的 JobKey，否则中心可能仍在等待计划完成。
                """),

            new("最后按现象查问题", """
                页面一直 Waiting，先确认 Host 已调用 StartAsync，再核对时区和首次触发时间。若是普通后台队列，检查前一项是否卡在无限循环或同步通信。

                显示已登记却看不到记录，先看保存的 handle.Snapshot。执行很快的任务可能已经从 GetActive 移除。找不到失败堆栈时查看 LastError 和应用日志。

                关闭页面后仍在执行，检查是否只释放了令牌源而没有调用 Cancel。取消后迟迟不结束，检查底层通信有没有接收令牌、是否设置了设备超时，以及业务代码有没有等待自身 Completion。

                重启后任务消失属于当前进程内设计。需要每次启动都运行的计划，应在 Host 启动后由业务模块重新登记。应用关闭期间没有桌面进程执行这些工作。
                """)
        ];
    }
}
