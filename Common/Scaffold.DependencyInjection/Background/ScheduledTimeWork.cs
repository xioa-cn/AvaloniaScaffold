using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Threading.Channels;
using Scaffold.DependencyInjection.Shared;

namespace Scaffold.DependencyInjection.Background;

/// <summary>回拨日同一钟点出现两次时，按绝对时刻选第一次、第二次，或跳过当天。</summary>
public enum AmbiguousTimePolicy { Earlier, Later, Skip }

public sealed record DailyWorkFailure(DateTimeOffset ScheduledAt, Exception Error);
public sealed record DailyWorkSkipped(DateTimeOffset ScheduledAt, DateTimeOffset ObservedAt);
/// <summary>单次计划正常结束的两种结果：工作已返回，或迟到超过容限、根本没有调用工作委托。</summary>
public enum OnceWorkResult { Executed, SkippedLate }
/// <summary>通知积压策略，不控制业务计划队列：有界等待、无界排队，或通道/执行槽满时丢弃新通知。</summary>
public enum NotificationBufferMode { BoundedWait, Unbounded, BoundedDropWrite }
public sealed record OnceWorkFailure(DateTimeOffset ScheduledAt, Exception Error);
public sealed record OnceWorkSkipped(DateTimeOffset ScheduledAt, DateTimeOffset ObservedAt);
/// <summary>单次计划的执行与通知策略；同一事件同时提供两个回调时优先调用异步版本。</summary>
/// <param name="MaxLateness">从计划时刻到准备执行的容限；null 表示过期仍执行，等于容限不跳过。</param>
public sealed record OnceWorkOptions(TimeSpan? MaxLateness = null) {
    /// <summary>从调用工作委托前开始计时；到期请求取消，不强制终止不响应令牌的工作。</summary>
    public TimeSpan? RunTimeout { get; init; }
    public Action<OnceWorkFailure>? OnFailure { get; init; }
    public Func<OnceWorkFailure, CancellationToken, ValueTask>? OnFailureAsync { get; init; }
    public Action<OnceWorkSkipped>? OnSkipped { get; init; }
    public Func<OnceWorkSkipped, CancellationToken, ValueTask>? OnSkippedAsync { get; init; }
}

/// <summary>按当地日历安排每一轮，而非每隔 24 小时执行；跳过或失败通知不代表整个计划结束。</summary>
public sealed record DailyWorkOptions {
    /// <summary>每轮工作独立使用的协作取消期限，不含等候到点和投递通知的时间。</summary>
    public TimeSpan? RunTimeout { get; init; }
    /// <summary>工作失败（含响应运行期限产生的超时）是否结束整个计划。通知失败不受此项控制。</summary>
    public bool StopOnFailure { get; init; }
    public TimeZoneInfo? TimeZone { get; init; }
    public AmbiguousTimePolicy AmbiguousTime { get; init; } = AmbiguousTimePolicy.Earlier;
    public TimeSpan? MaxLateness { get; init; } = TimeSpan.FromMinutes(5);
    public Action<DailyWorkFailure>? OnFailure { get; init; }
    public Action<DailyWorkSkipped>? OnSkipped { get; init; }
    public Func<DailyWorkFailure, CancellationToken, ValueTask>? OnFailureAsync { get; init; }
    public Func<DailyWorkSkipped, CancellationToken, ValueTask>? OnSkippedAsync { get; init; }
}

public interface IScheduledTimeWork {
    /// <summary>在指定绝对时刻执行一次，默认迟到仍执行。返回任务代表工作结束，而非成功入队。</summary>
    Task ScheduleOnceAsync(DateTimeOffset executeAt, Func<CancellationToken, Task> work, CancellationToken cancellationToken = default);
    /// <summary>登记有迟到策略的单次工作；正常完成区分执行与跳过，取消和异常通过返回任务传播。</summary>
    Task<OnceWorkResult> ScheduleOnceAsync(DateTimeOffset executeAt, Func<CancellationToken, Task> work, CancellationToken cancellationToken, OnceWorkOptions options);
    /// <summary>在调度器本地时区每天执行；默认迟到超过五分钟跳过。返回任务代表整条计划，不是当天的一轮。</summary>
    Task ScheduleDailyAsync(TimeOnly time, Func<CancellationToken, Task> work, CancellationToken cancellationToken = default);
    /// <summary>登记指定时区和失败策略的每日计划；取消令牌同时用于结束等待和请求正在运行的工作退出。</summary>
    Task ScheduleDailyAsync(TimeOnly time, Func<CancellationToken, Task> work, CancellationToken cancellationToken, DailyWorkOptions options);
}

public static class ScheduledTimeWorkExtensions {
    /// <summary>在 Host 根容器注册共享队列与托管执行器，默认四个通知读取器、有界等待。</summary>
    public static IServiceCollection AddScheduledTimeWork(this IServiceCollection services, int maxConcurrency = 4) =>
        AddScheduledTimeWork(services, maxConcurrency, notificationConcurrency: 4);

    /// <summary>分别设置业务与通知并发数；通知缓冲区满时等待空位。</summary>
    public static IServiceCollection AddScheduledTimeWork(this IServiceCollection services, int maxConcurrency, int notificationConcurrency) =>
        AddScheduledTimeWork(services, maxConcurrency, notificationConcurrency, NotificationBufferMode.BoundedWait);

    /// <summary>指定通知缓冲策略；默认通知超过分发期限时立即使该委托冷却。</summary>
    public static IServiceCollection AddScheduledTimeWork(this IServiceCollection services, int maxConcurrency, int notificationConcurrency, NotificationBufferMode bufferMode) =>
        AddScheduledTimeWork(services, maxConcurrency, notificationConcurrency, bufferMode, openCircuitOnNotificationTimeout: true);

    /// <summary>为同一 Host 的模块和执行器提供同一调度队列；已有非 keyed 的接口注册时保留原配置。</summary>
    /// <remarks>关闭通知超时熔断仅改变调度器对分发超时的冷却策略，不改变工作期限或普通回调失败计数规则。</remarks>
    public static IServiceCollection AddScheduledTimeWork(this IServiceCollection services, int maxConcurrency, int notificationConcurrency, NotificationBufferMode bufferMode, bool openCircuitOnNotificationTimeout) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConcurrency);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(notificationConcurrency);
        if (!Enum.IsDefined(bufferMode)) throw new ArgumentOutOfRangeException(nameof(bufferMode));
        if (services.Any(entry => !entry.IsKeyedService && entry.ServiceType == typeof(IScheduledTimeWork))) return services;
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ScheduledTimeQueue>();
        services.AddHostShared(ServiceDescriptor.Singleton<IScheduledTimeWork>(provider => provider.GetRequiredService<ScheduledTimeQueue>()));
        services.AddHostedService(provider => new ScheduledTimeWork(provider.GetRequiredService<ScheduledTimeQueue>(),
            provider.GetRequiredService<TimeProvider>(), provider.GetRequiredService<ILogger<ScheduledTimeWork>>(), maxConcurrency, notificationConcurrency, bufferMode, openCircuitOnNotificationTimeout));
        return services;
    }
}

internal sealed class ScheduledTimeWork(ScheduledTimeQueue queue, TimeProvider clock, ILogger<ScheduledTimeWork> logger, int maxConcurrency, int notificationConcurrency, NotificationBufferMode bufferMode, bool openCircuitOnNotificationTimeout) : BackgroundService {
    private readonly Channel<Func<CancellationToken, ValueTask>> _notifications = bufferMode == NotificationBufferMode.Unbounded
        ? Channel.CreateUnbounded<Func<CancellationToken, ValueTask>>(new UnboundedChannelOptions { SingleReader = notificationConcurrency == 1 })
        : Channel.CreateBounded<Func<CancellationToken, ValueTask>>(new BoundedChannelOptions(256) { SingleReader = notificationConcurrency == 1, FullMode = BoundedChannelFullMode.Wait });
    private int _disposed;
    private readonly Lock _slotLifetime = new();
    // 初值是服务自身的引用；等槽者和真实调用各沿用本次分发取得的一份引用，避免停机时提前释放信号量。
    private int _slotReferences = 1;
    private void ReleaseSlotReference() {
        lock (_slotLifetime) {
            if (--_slotReferences == 0) _callbackSlots.Dispose();
        }
    }
    private static readonly TimeSpan NotificationDeadline = TimeSpan.FromSeconds(30);
    private readonly SemaphoreSlim _callbackSlots = new((int)Math.Min(2L * notificationConcurrency, int.MaxValue));
    private sealed class CallbackHealth { internal int Failures; internal long RetryAt; }
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Delegate, CallbackHealth> _callbackHealth = new();

    /// <summary>把通知交给独立通道。本方法的完成只表示写入或按策略放弃，不表示用户回调已经成功。</summary>
    private ValueTask NotifyAsync<T>(T message, Action<T>? sync, Func<T, CancellationToken, ValueTask>? asyncCallback, CancellationToken cancellationToken) {
        if (sync is null && asyncCallback is null) return ValueTask.CompletedTask;
        long? queuedAt = queue.Metrics.NotificationQueueWait.Enabled ? clock.GetTimestamp() : null;
        async ValueTask Callback(CancellationToken token) {
            if (queuedAt is { } submitted) queue.Metrics.NotificationQueueWait.Record(clock.GetElapsedTime(submitted).TotalMilliseconds);
            // 按真实委托对象而非方法名共享失败历史；同一方法的新委托不继承另一对象的冷却时间。
            var health = _callbackHealth.GetOrCreateValue((Delegate?)asyncCallback ?? sync!);
            if (token.IsCancellationRequested || Volatile.Read(ref health.RetryAt) > Environment.TickCount64) {
                queue.Metrics.NotificationsDropped.Add(1);
                return;
            }
            lock (_slotLifetime) {
                if (Volatile.Read(ref _disposed) != 0) return;
                _slotReferences++;
            }
            var acquired = false;
            CancellationTokenSource? deadline = null, wait = null;
            Task invocation = Task.CompletedTask;
            void ReleaseSlot() {
                try {
                    try { wait?.Dispose(); } finally { deadline?.Dispose(); }
                } catch (Exception error) { logger.LogError(error, "通知取消资源释放失败。"); }
                finally {
                    try { if (acquired) _callbackSlots.Release(); }
                    catch (Exception error) { logger.LogError(error, "通知执行槽归还失败。"); }
                    finally { ReleaseSlotReference(); }
                }
            }
            try {
                long? slotStart = queue.Metrics.NotificationSlotWait.Enabled ? clock.GetTimestamp() : null;
                try {
                    if (bufferMode == NotificationBufferMode.BoundedDropWrite) acquired = _callbackSlots.Wait(0);
                    else { await _callbackSlots.WaitAsync(token).ConfigureAwait(false); acquired = true; }
                } finally {
                    if (slotStart is { } started) queue.Metrics.NotificationSlotWait.Record(clock.GetElapsedTime(started).TotalMilliseconds);
                }
                if (!acquired) { queue.Metrics.NotificationsDropped.Add(1); return; }
                // 取得槽后才开始计时。线程池排队与回调执行共用一个期限，reader 不直接运行同步回调。
                deadline = new CancellationTokenSource(NotificationDeadline, clock);
                wait = CancellationTokenSource.CreateLinkedTokenSource(token, deadline.Token);
                var dispatchToken = wait.Token;
                invocation = Task.Run(async () => {
                    using var scope = queue.EnterCallback();
                    dispatchToken.ThrowIfCancellationRequested();
                    if (asyncCallback is not null) await asyncCallback(message, dispatchToken).ConfigureAwait(false);
                    else sync!(message);
                });
                await invocation.WaitAsync(dispatchToken).ConfigureAwait(false);
                Interlocked.Exchange(ref health.Failures, 0);
            } catch (OperationCanceledException error) when (!token.IsCancellationRequested && deadline?.IsCancellationRequested == true) {
                if (openCircuitOnNotificationTimeout) Volatile.Write(ref health.RetryAt, Environment.TickCount64 + 60_000);
                throw new TimeoutException("定点任务通知超过分发期限。", error);
            } catch (Exception) when (!token.IsCancellationRequested) {
                if (Interlocked.Increment(ref health.Failures) >= 3) {
                    Volatile.Write(ref health.RetryAt, Environment.TickCount64 + 60_000);
                    Interlocked.Exchange(ref health.Failures, 0);
                }
                throw;
            } finally {
                // reader 超时退出不等于用户代码已退出；实际调用结束前必须保留槽和令牌源。
                if (invocation.IsCompleted) { _ = invocation.Exception; ReleaseSlot(); }
                else _ = invocation.ContinueWith(completed => { _ = completed.Exception; ReleaseSlot(); },
                    CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }
        }
        if (bufferMode != NotificationBufferMode.BoundedDropWrite) return _notifications.Writer.WriteAsync(Callback, cancellationToken);
        if (!_notifications.Writer.TryWrite(Callback)) queue.Metrics.NotificationsDropped.Add(1);
        return ValueTask.CompletedTask;
    }

    /// <summary>读到通道结束；单条回调异常记日志后继续，不让订阅者的错误终止通知循环。</summary>
    private async Task DispatchNotificationsAsync(CancellationToken token) {
        await foreach (var callback in _notifications.Reader.ReadAllAsync().ConfigureAwait(false)) {
            try { await callback(token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception error) { logger.LogError(error, "定点任务通知回调失败。"); }
        }
    }

    /// <summary>一个业务 worker 每次独占处理一项。单项错误在本轮隔离；连续读队列失败才逐步退避并上报全局故障。</summary>
    private async Task ConsumeAsync(CancellationToken token) {
        var backoff = 100;
        while (!token.IsCancellationRequested) {
            ScheduledPlan? plan;
            try { plan = await queue.TakeDueAsync(token).ConfigureAwait(false); }
            catch (Exception error) when (!token.IsCancellationRequested && error is not (OutOfMemoryException or AccessViolationException)) {
                if (backoff >= 3200) {
                    queue.Complete(error);
                    logger.LogCritical(error, "连续六次读取失败，已关闭定点调度器。");
                    throw;
                }
                queue.Metrics.ReadRetries.Add(1);
                logger.LogError(error, "读取定点任务失败，{Delay} 毫秒后重试。", backoff);
                await Task.Delay(backoff, token).ConfigureAwait(false);
                backoff = Math.Min(backoff * 2, 5000);
                continue;
            }
            if (plan is null) return;
            backoff = 100;
            try { await RunOnceAsync(plan, token).ConfigureAwait(false); }
            catch (Exception error) when (error is not (OutOfMemoryException or AccessViolationException)) {
                plan.Completion.TrySetException(error);
                logger.LogError(error, "任务处理器异常，继续消费下一项。");
            }
        }
    }

    // 首个故障可能先于排空任务返回 Host；仍需观察排空任务后续产生的异常。
    private static void ObserveFault(Task task) => _ = task.ContinueWith(completed => { _ = completed.Exception; },
        CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        var lifetime = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var failure = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // 只有逃出 worker 循环的故障才关闭队列；先发布失败，再等待其他运行项协作取消。
        async Task Supervise(Func<CancellationToken, Task> worker) {
            try { await worker(lifetime.Token).ConfigureAwait(false); }
            catch (Exception error) when (!lifetime.IsCancellationRequested) {
                queue.Complete(error);
                var cancellation = lifetime.CancelAsync();
                failure.TrySetException(error);
                await cancellation.ConfigureAwait(false);
            }
        }
        // 通知的生产者是业务 worker：必须等生产者退出后才封闭写端，让 reader 读完或跳过剩余项。
        async Task DrainAsync() {
            using (lifetime) {
                var notifications = Task.WhenAll(Enumerable.Range(0, notificationConcurrency).Select(_ => Supervise(DispatchNotificationsAsync)));
                try {
                    await Task.WhenAll(Enumerable.Range(0, maxConcurrency).Select(_ => Task.Run(() => Supervise(ConsumeAsync)))).ConfigureAwait(false);
                } finally {
                    queue.Complete();
                    _notifications.Writer.TryComplete();
                    await notifications.ConfigureAwait(false);
                }
            }
        }
        var drained = DrainAsync();
        ObserveFault(drained);
        await Task.WhenAny(failure.Task, drained).ConfigureAwait(false);
        await (failure.Task.IsCompleted ? failure.Task : drained).ConfigureAwait(false);
    }

    /// <summary>处理本轮：检查取消与迟到，执行或跳过，投递相应通知，最后结束单次计划或重新登记每日计划。</summary>
    private async ValueTask RunOnceAsync(ScheduledPlan plan, CancellationToken stoppingToken) {
        try {
            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(plan.Token, stoppingToken);
            var token = lifetime.Token;
            token.ThrowIfCancellationRequested();
            var now = clock.GetUtcNow();
            var maxLateness = plan.Options is { } daily ? daily.MaxLateness : plan.OnceOptions!.MaxLateness;
            var recordLateness = queue.Metrics.Lateness.Enabled;
            var lateness = maxLateness.HasValue || recordLateness ? now - plan.Due : default;
            var execute = maxLateness is not { } tolerance || lateness <= tolerance;
            if (recordLateness) queue.Metrics.Lateness.Record(lateness.TotalMilliseconds);
            if (!execute) queue.Metrics.Skipped.Add(1);
            if (execute) {
                try {
                    using var scope = queue.EnterCallback();
                    var limit = plan.Options?.RunTimeout ?? plan.OnceOptions?.RunTimeout;
                    using var deadline = limit is { } duration ? new CancellationTokenSource(duration, clock) : null;
                    using var run = deadline is null ? null : CancellationTokenSource.CreateLinkedTokenSource(token, deadline.Token);
                    try { await plan.Work(run?.Token ?? token).ConfigureAwait(false); }
                    // 只有工作以取消异常响应期限、且计划/Host 未取消时才转换成超时；正常返回不事后改判。
                    catch (OperationCanceledException error) when (!token.IsCancellationRequested && deadline?.IsCancellationRequested == true) {
                        throw new TimeoutException("定点任务执行超时。", error);
                    }
                }
                catch (Exception error) when (plan.Options is not null && !token.IsCancellationRequested) {
                    queue.Metrics.Failed.Add(1);
                    if (plan.Options.StopOnFailure) plan.Completion.TrySetException(error);
                    logger.LogError(error, "每日任务在 {Due} 的执行失败。", plan.Due);
                    await NotifyAsync(new DailyWorkFailure(plan.Due, error), plan.Options.OnFailure, plan.Options.OnFailureAsync, token).ConfigureAwait(false);
                    if (plan.Options.StopOnFailure) return;
                }
                catch (Exception error) when (plan.OnceOptions is { } failureOptions && error is not OperationCanceledException) {
                    plan.Completion.TrySetException(error);
                    queue.Metrics.Failed.Add(1);
                    await NotifyAsync(new OnceWorkFailure(plan.Due, error), failureOptions.OnFailure, failureOptions.OnFailureAsync, token).ConfigureAwait(false);
                    return;
                }
            } else if (plan.Options is { } options) {
                await NotifyAsync(new DailyWorkSkipped(plan.Due, now), options.OnSkipped, options.OnSkippedAsync, token).ConfigureAwait(false);
            } else if (plan.OnceOptions is { } once) {
                await NotifyAsync(new OnceWorkSkipped(plan.Due, now), once.OnSkipped, once.OnSkippedAsync, token).ConfigureAwait(false);
            }
            if (plan.Time is null) plan.Completion.TrySetResult(execute ? OnceWorkResult.Executed : OnceWorkResult.SkippedLate);
            else {
                token.ThrowIfCancellationRequested();
                var zone = plan.Options!.TimeZone ?? clock.LocalTimeZone;
                // 按应执行日记账：昨天 23:59 的任务今天凌晨才结束，不能因此跳过今天的 23:59。
                var last = TimeZoneInfo.ConvertTime(plan.Due, zone).Date;
                plan.SetNext(clock, last);
                queue.Enqueue(plan, recurring: true);
            }
        } catch (OperationCanceledException error) { plan.Completion.TrySetCanceled(error.CancellationToken); }
        catch (Exception error) {
            if (plan.Completion.TrySetException(error)) {
                queue.Metrics.Failed.Add(1);
                if (plan.OnceOptions is { } once) await NotifyAsync(new OnceWorkFailure(plan.Due, error), once.OnFailure, once.OnFailureAsync, stoppingToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>发起基类停止流程后立即关队列，不等返回的 Task 完成；已出队工作通过停止令牌协作退出。</summary>
    public override Task StopAsync(CancellationToken cancellationToken) {
        try { return base.StopAsync(cancellationToken); }
        finally { queue.Complete(); }
    }

    /// <summary>不再接纳新的回调槽引用；仍在运行的回调负责归还最后一份引用，不在这里强制释放信号量。</summary>
    public override void Dispose() {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try { base.Dispose(); }
        finally {
            try { queue.Complete(); } finally { ReleaseSlotReference(); }
        }
    }
}
