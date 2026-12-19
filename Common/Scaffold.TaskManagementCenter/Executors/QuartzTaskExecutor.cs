using Microsoft.Extensions.Logging;
using Quartz;

namespace Scaffold.TaskManagementCenter;

/// <summary>负责中心专属 Quartz 作业的登记、异常回滚、巡检绑定与清理。活动表由 TaskRegistry 维护，业务状态由句柄维护。</summary>
/// <param name="factory">Host 共享的 Quartz 工厂。</param>
/// <param name="clock">未指定起始时间和时区时使用的时钟。</param>
/// <param name="monitor">跟踪触发器状态的统一巡检服务。</param>
/// <param name="logger">沿用任务中心的日志分类和可选日志工厂。</param>
internal sealed class QuartzTaskExecutor(ISchedulerFactory factory, TimeProvider clock, TaskMonitorService monitor, ILogger logger) {
    /// <summary>中心专用的 Quartz 作业组和触发器组。共享调度器上的其他组即使有同名作业，也不由本中心处理。</summary>
    internal const string QuartzGroup = "Scaffold.TaskManagementCenter";

    /// <summary>写入 Quartz 作业的归属标识键，只允许本中心清理自己登记的作业。</summary>
    private const string OwnerKey = QuartzGroup + ".Owner";

    /// <summary>区分同一中心先后登记的同名作业，清理时同时核对中心标识和这次登记的标识。</summary>
    private const string RegistrationKey = QuartzGroup + ".Registration";

    /// <summary>整个中心实例的独有标识。清理重试耗尽后，下次复用 ID 时据此识别同一 Host 遗留的旧作业。</summary>
    private readonly string _owner = Guid.NewGuid().ToString("N");

    /// <summary>为一次登记创建一个 Quartz 作业和一个触发器，并把登记与执行完成分成两个等待阶段。</summary>
    /// <param name="entry">已占用业务 ID 的 Cron 或 Interval 计划。作业名称使用业务 ID，触发器名称使用登记时生成的唯一值。</param>
    /// <returns>等待外层 Task 表示 Quartz 已接受登记。内层 Task 在计划结束且清理尝试完成后返回，交给 ObserveAsync 等待。</returns>
    internal async Task<Task> RegisterAsync(ManagedTask entry) {
        var plan = entry.Snapshot;
        var key = new JobKey(plan.Id, QuartzGroup);
        var job = JobBuilder.Create<TaskManagementCenter.DispatchJob>().WithIdentity(key).UsingJobData(OwnerKey, _owner)
            .UsingJobData(RegistrationKey, entry.RegistrationId).Build();
        var trigger = TriggerBuilder.Create().WithIdentity(entry.RegistrationId, QuartzGroup).ForJob(key);
        switch (plan.Schedule) {
            case TaskSchedule.Cron cron:
                ArgumentException.ThrowIfNullOrWhiteSpace(cron.Expression);
                // DoNothing 跳过已错过的时间点。若没有下一次触发，则由统一巡检服务通知句柄结束。
                trigger.WithCronSchedule(cron.Expression, builder => builder.InTimeZone(cron.TimeZone ?? clock.LocalTimeZone)
                    .WithMisfireInstruction(CronTriggerMisfireInstruction.DoNothing));
                break;
            case TaskSchedule.Interval interval:
                if (interval.Every < TimeSpan.FromMilliseconds(1) || interval.Count is <= 0)
                    throw new ArgumentOutOfRangeException(nameof(interval), "间隔至少为一毫秒，总次数必须为正数。");
                // 固定本次实际使用的起点，以整除验证剩余范围，避免间隔乘以次数时溢出。
                var start = interval.StartAt ?? clock.GetUtcNow();
                var intervals = (interval.Count ?? 2) - 1; // 无限重复时至少能表示第二次触发。
                if (intervals > 0 && interval.Every.Ticks >
                    (DateTimeOffset.MaxValue.Ticks - Math.Max(start.Ticks, start.UtcTicks)) / intervals)
                    throw new ArgumentOutOfRangeException(nameof(interval), "按起始时间、间隔和次数计算的触发时间超出日期范围。");
                trigger.StartAt(start);
                trigger.WithSimpleSchedule(builder => {
                    builder.WithInterval(interval.Every);
                    // Quartz 的 RepeatCount 不包括第一次执行，对外只暴露总次数。
                    if (interval.Count is { } count) builder.WithRepeatCount(count - 1);
                    else builder.RepeatForever();
                });
                break;
        }

        var scheduler = await factory.GetScheduler(entry.Token).ConfigureAwait(false);
        var built = trigger.Build();
        DateTimeOffset first;
        try {
            try {
                first = await scheduler.ScheduleJob(job, built, cancellationToken: entry.Token).ConfigureAwait(false);
            } catch (ObjectAlreadyExistsException) {
                // 只允许回收同一中心上次清理失败的旧作业，不能覆盖其他模块或本次已写入的作业。
                var existing = await scheduler.GetJobDetail(key, entry.Token).ConfigureAwait(false);
                if (existing is null || !existing.JobDataMap.TryGetValue(OwnerKey, out var owner) || !Equals(owner, _owner)
                    || !existing.JobDataMap.TryGetValue(RegistrationKey, out var prior)
                    || prior is not string oldId || oldId == entry.RegistrationId || !Guid.TryParseExact(oldId, "N", out _))
                    throw;
                var oldKey = new TriggerKey(oldId, QuartzGroup);
                // 旧监听器仍可能按 JobKey 发出停止全部触发器的指令，不能让它误伤同名新作业。
                using var drain = CancellationTokenSource.CreateLinkedTokenSource(entry.Token);
                drain.CancelAfter(TimeSpan.FromSeconds(3));
                await scheduler.PauseTrigger(oldKey, drain.Token).ConfigureAwait(false);
                while (await TaskMonitorService.HasPendingFireAsync(scheduler, oldKey, drain.Token).ConfigureAwait(false))
                    await Task.Delay(20, drain.Token).ConfigureAwait(false);
                await scheduler.UnscheduleJob(oldKey, entry.Token).ConfigureAwait(false);
                first = await scheduler.ScheduleJob(job, built, cancellationToken: entry.Token).ConfigureAwait(false);
            }
        } catch {
            // 存储可能已提交，但后续监听器或调用链又抛出异常。先让临时分发退出，再使用独立令牌补偿。
            entry.ConfirmQuartzRegistration(false);
            await CleanupQuartzAsync(scheduler, entry, built).ConfigureAwait(false);
            throw;
        }
        entry.AttachQuartz(scheduler, built.Key, first);
        entry.ConfirmQuartzRegistration(true);
        return WaitAndRemoveAsync();

        // 成功、跳过、异常或取消都先清理 Quartz。若重试耗尽，在最终快照保留清理错误。
        async Task<ScheduledTaskState> WaitAndRemoveAsync() {
            try {
                // 所有 Quartz 计划只等待完成信号。离开 try 时先解除巡检，再删除 Quartz 作业。
                using var watch = monitor.Track(entry, scheduler, built);
                return await entry.QuartzDone.ConfigureAwait(false);
            } finally {
                await CleanupQuartzAsync(scheduler, entry, built).ConfigureAwait(false);
            }
        }
    }

    /// <summary>最多尝试三次移除本次登记的触发器。单独记录最终清理错误，避免 finally 抛出异常覆盖原始业务错误。</summary>
    /// <param name="scheduler">本次登记使用的调度器。清理时不使用已经取消的计划令牌。</param>
    /// <param name="entry">原始句柄，最终清理失败写入其 CleanupError。</param>
    /// <param name="trigger">本次登记的触发器，供查询正在收尾的原生作业。</param>
    /// <returns>清理完成或已将失败信息留给调用方。</returns>
    private async Task CleanupQuartzAsync(IScheduler scheduler, ManagedTask entry, ITrigger trigger) {
        var id = entry.Snapshot.Id;
        var registration = entry.RegistrationId;
        var native = entry.Snapshot.LastError is JobExecutionException;
        // 存储可能同步阻塞或无视取消。把整组串行重试与句柄等待分开，迟到的结果只处理登记专属触发器。
        var cleanup = Task.Run(() => RemoveTriggerAsync(scheduler, trigger, id, registration, native));
        try {
            await cleanup.WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        } catch (TimeoutException error) when (!cleanup.IsFaulted) {
            var timeout = new TimeoutException("Quartz 清理超过三秒，后续结果将写入日志。", error);
            entry.RecordCleanupFailure(timeout);
            TaskLog.CleanupDelayed(logger, id, timeout);
            // 不再并发重试同一个存储操作。原调用退出后仍由它自己的重试流程继续补偿。
            _ = cleanup.ContinueWith(done => { _ = done.Exception; }, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        } catch (Exception error) {
            entry.RecordCleanupFailure(error);
        }
    }

    /// <summary>按登记身份串行清理。只保留调度器和标识，迟到操作不引用业务句柄，也不会修改已发布的历史。</summary>
    /// <param name="scheduler">原登记所在的调度器。</param>
    /// <param name="trigger">只允许清理这个唯一触发器。</param>
    /// <param name="id">日志中的业务 ID。</param>
    /// <param name="registration">清理前必须核对的旧登记标识。</param>
    /// <param name="native">是否需要等待 Quartz 处理原生作业指令。</param>
    private async Task RemoveTriggerAsync(IScheduler scheduler, ITrigger trigger, string id, string registration, bool native) {
        const int attempts = 3;
        for (var attempt = 1; attempt <= attempts; attempt++) {
            try {
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                // 让 Quartz 先处理原生异常的监听通知和取消触发器指令，避免旧指令影响复用同一 ID 的新作业。
                if (native) {
                    // 高频计划可能在上一轮刚退出时就预留了下一轮。先暂停本次唯一触发器，
                    // 否则一直有新的预留实例，等待“没有在途请求”可能耗尽全部清理期限。
                    await scheduler.PauseTrigger(trigger.Key, deadline.Token).ConfigureAwait(false);
                    while (await TaskMonitorService.HasPendingFireAsync(scheduler, trigger.Key, deadline.Token).ConfigureAwait(false))
                        await Task.Delay(20, deadline.Token).ConfigureAwait(false);
                }
                var current = await scheduler.GetJobDetail(trigger.JobKey, deadline.Token).ConfigureAwait(false);
                if (current is null || !current.JobDataMap.TryGetValue(OwnerKey, out var owner) || !Equals(owner, _owner)
                    || !current.JobDataMap.TryGetValue(RegistrationKey, out var stored)
                    || !Equals(stored, registration))
                    return;
                // 作业按业务 ID 命名，查完归属后它仍可能被其他模块替换。只移除本次登记的唯一触发器，
                // 非持久作业失去最后一个触发器后由 Quartz 一并回收，不能回退到按可复用的 JobKey 删除。
                await scheduler.UnscheduleJob(trigger.Key, deadline.Token).ConfigureAwait(false);
                return;
            } catch (Exception error) {
                TaskLog.CleanupFailed(logger, id, attempt, error);
                if (attempt == attempts) throw;
                await Task.Delay(100 * attempt).ConfigureAwait(false);
            }
        }
    }
}