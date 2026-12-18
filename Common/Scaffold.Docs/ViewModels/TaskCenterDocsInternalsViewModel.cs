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
            new("运行 Demo，追踪三个采集周期", "按钮登记一个总共三轮的 Quartz 计划。每轮模拟 100 毫秒通信，间隔一秒。顶部通常在两秒多后显示 Succeeded、执行 3 次、失败 0 次。想看清每一步，可以先在下方提到的三个位置打断点，再点击按钮。",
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

            new("先打开这四个文件", """
                在 Common/Scaffold.TaskManagementCenter 中打开 ITaskManagementCenter.cs，看两个 ScheduleAsync 重载、时间规则、句柄和快照。TaskManagementExtensions.cs 决定容器里有哪些实例。TaskManagementCenter.cs 负责登记、选择执行器和停止服务。ManagedTask.cs 记录这一份计划每轮的状态和最终结果。

                建议依次在 TaskManagementCenter.RegisterAsync、ManagedTask.RunAsync 中调用 work 的位置、ManagedTask.FinishAsync 打断点。运行上面的三轮示例时，正常会依次停在登记一次、业务执行三次、最终清理一次。后面的源码节选用于对照阅读，不要把它们粘贴到业务模块中。
                """),

            new("一、容器怎样让多个模块管理同一份计划", """
                AddTaskManagementCenter 会构造一份服务描述，解析 ITaskManagementCenter 时返回同一个 TaskManagementCenter 单例。ConfigureSharedServices 把这份描述加入共享注册表。AddSharedService 封存注册后，模块子容器拿到根容器解析的对象。Host 还把同一个中心当作托管服务，以便退出时通知它收尾。

                这解释了为什么不同模块不能同时登记两个同名活动计划。若一个模块用 Docs.Read，另一个模块也用 Docs.Read，第二次会被拒绝。可以用 Production.Line01.Read 和 Quality.Line01.Read 表示不同业务。若两份工作访问同一台设备，设备层仍需自己处理并发。
                """),

            new("二、先占用 ID，再提交到执行器", "RegisterAsync 会在锁内检查是否已停止接收任务、ID 是否重复，然后将条目放进活动表。这个顺序让立即触发的 Quartz 作业能够找到委托。锁的范围很短，实际设备通信不会在这把锁里执行。两处同时登记同名任务时，即便先用 Find 都查不到，最终也只会有一个成功。",
                """
                ManagedTask entry;
                lock (_gate) {
                    if (_stopping) throw new InvalidOperationException("任务中心已停止接收任务。");
                    if (_active.ContainsKey(id)) throw new InvalidOperationException($"任务“{id}”已登记。");
                    entry = new ManagedTask(id, schedule, work, clock, cancellationToken);
                    _active.Add(id, entry);
                }
                """),

            new("三、一次登记如何走向三个执行器", """
                下面是 RegisterAsync 的分发代码。Background 走优先级队列，Once 和 Daily 共用定点队列，Interval 和 Cron 进入 RegisterQuartzAsync。每个分支最终都提供一个代表计划寿命的 Task。

                后台队列和定点队列的方法直接交回完成任务。Quartz 要先等待 ScheduleJob 登记成功，再取得用于等待整个计划的任务。ObserveAsync 在后台观察最终结果，调用者此时已经能用返回的句柄查询或取消。如果某个分支登记失败，异常处理会撤销占用的 ID，再把错误交给调用方。
                """,
                """
                Task lifetime = schedule switch {
                    TaskSchedule.Background rule => background.EnqueueAsync(entry.RunAsync, rule.Priority,
                        cancellationToken: entry.Token),
                    TaskSchedule.Once rule => scheduled.ScheduleOnceAsync(rule.At, entry.RunAsync, entry.Token,
                        rule.Options ?? new OnceWorkOptions()),
                    TaskSchedule.Daily rule => scheduled.ScheduleDailyAsync(rule.At, entry.RunAsync, entry.Token,
                        rule.Options ?? new DailyWorkOptions()),
                    TaskSchedule.Cron or TaskSchedule.Interval => await RegisterQuartzAsync(entry).ConfigureAwait(false),
                    _ => throw new ArgumentOutOfRangeException(nameof(schedule))
                };
                _ = ObserveAsync(entry, lifetime, Remove);
                return entry;
                """),

            new("四、后台和定点任务由谁唤醒", """
                在 Common/Scaffold.DependencyInjection/Background 中，BackgroundWorkQueue 把待执行项放进对应优先级的链表。后台消费者 BackgroundWork 依次取出工作，创建关联令牌，等待本轮委托返回。等待中的任务被取消时可以直接从队列移除。

                ScheduledTimeQueue 按到期时间组织计划。ScheduledTimeWork 取走到期项，检查是否迟到，运行委托并应用超时策略。每日计划会根据指定时区和下一日的钟点重新计算。定点工作或通知回调执行期间，不能再向同一个定点调度器登记新计划。确实需要每天重复时直接选择 Daily。
                """),

            new("五、Quartz 如何知道要调用哪个委托", """
                RegisterQuartzAsync 创建统一的 DispatchJob。JobKey 的组固定为 Scaffold.TaskManagementCenter，名称就是传入的 ID。每次登记都有新的 RegistrationId，作为触发器名称。触发时除了按名称查找当前任务，还要核对触发器名称，避免上一份计划迟到的触发调用同名新任务。

                DisallowConcurrentExecution 根据 JobKey 限制同一计划重叠。业务方法里若自己启动另一个 Task 就立即返回，Quartz 会认为本轮结束。要让防重入生效，必须 await 实际业务。下方是分发作业的源码。
                """,
                """
                [DisallowConcurrentExecution]
                internal sealed class DispatchJob(TaskManagementCenter center) : IJob {
                    public ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default) {
                        var key = context.JobDetail.Key;
                        if (key.Group != QuartzGroup || center.Find(key.Name) is not ManagedTask entry
                            || entry.RegistrationId != context.Trigger.Key.Name) return ValueTask.CompletedTask;
                        return entry.RunQuartzAsync(context, cancellationToken, center.Logger);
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
                真正进入工作委托前，ManagedTask.RunAsync 在锁内设置 Running、记录本轮开始时间并增加 RunCount。委托完成后更新结束时间。重复任务单轮发生异常时记录最近异常和失败次数，由规则决定是否继续。

                ObserveAsync 等待计划结束。一次定点计划返回 SkippedLate 时会转换为 Skipped。停止时由 FinishAsync 清除工作委托、释放外部取消登记及内部令牌源，更新最终快照并从活动表移除 ID，最后完成 Completion。之后读取旧句柄仍能看到结果。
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

            new("为什么每轮都能拿到新的作用域", "ScheduleAsync<TJob> 在登记时先检查根容器是否认识这个类型。每次被触发时才创建异步作用域，在作用域中解析 TJob，等待 Execute 返回后自动释放。Scoped 依赖不会一直存活到下一轮。若把 TJob 注册为 Singleton，它仍会复用同一个对象。下方是实际实现。",
                """
                return RegisterAsync(id, schedule, async (context, token) => {
                    await using var scope = scopes.CreateAsyncScope();
                    var job = scope.ServiceProvider.GetRequiredService<TJob>();
                    await job.Execute(context!, token).ConfigureAwait(false);
                }, cancellationToken);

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
