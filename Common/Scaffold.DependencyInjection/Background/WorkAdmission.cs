namespace Scaffold.DependencyInjection.Background;

/// <summary>把资源申请和业务执行分开。内置队列可在申请未完成时继续取下一项，自定义队列直接调用 RunAsync 仍会先申请资源。</summary>
/// <param name="acquire">等待本轮所需资源，返回只在本轮有效的释放凭据。</param>
/// <param name="execute">已经取得资源后执行的工作。</param>
public sealed class WorkAdmission(Func<CancellationToken, ValueTask<IDisposable>> acquire,
    Func<CancellationToken, Task> execute) {
    /// <summary>内置队列在执行迟到校验之前调用的资源申请入口。</summary>
    internal Func<CancellationToken, ValueTask<IDisposable>> Acquire { get; } = acquire;

    /// <summary>已取得资源后交给原执行器的业务委托，避免重复申请。</summary>
    internal Func<CancellationToken, Task> Execute { get; } = execute;

    /// <summary>交给队列的统一委托。直接调用时自行维护资源生命周期。</summary>
    /// <param name="token">本次资源等待和业务执行的取消令牌。</param>
    public async Task RunAsync(CancellationToken token) {
        using var lease = await Acquire(token).ConfigureAwait(false);
        await Execute(token).ConfigureAwait(false);
    }
}

/// <summary>只在实际处理工作时占用执行名额。等待资源的工作由队列跟踪，停机时等它们全部退出。</summary>
/// <param name="capacity">业务并发上限，后台队列固定为一，定点队列沿用注册时的配置。</param>
internal sealed class WorkDispatch(int capacity) {
    /// <summary>普通工作与资源等待结束的工作共用同一组名额。</summary>
    private readonly SemaphoreSlim _slots = new(capacity, capacity);

    /// <summary>保护尚未收尾的异步申请集合，锁内不调用外部代码。</summary>
    private readonly Lock _gate = new();

    /// <summary>仅记录曾让出执行位置的工作，防止停止服务时遗漏通知或资源释放。</summary>
    private readonly HashSet<Task> _pending = [];

    /// <summary>仍受后台队列容量限制的延后工作数。</summary>
    internal int PendingCount { get { lock (_gate) return _pending.Count; } }

    /// <summary>原执行器完成单项工作，包含取消、业务失败、迟到通知和每日重排。</summary>
    /// <param name="work">业务入口，申请失败时只传递异常，不调用原始业务。</param>
    /// <param name="admissionError">资源申请或等待执行名额时的错误。定点执行器据此区分主动过期、取消和真实故障。</param>
    internal delegate Task InvokeWork(Func<CancellationToken, Task> work, Exception? admissionError);

    /// <summary>设备忙时让消费者继续取项。取得设备后仍须通过并发限制，再由原执行器检查迟到、取消并处理结果。</summary>
    /// <param name="work">原始入队委托，只有显式使用 WorkAdmission 的工作才会分离申请阶段。</param>
    /// <param name="plan">计划取消令牌。</param>
    /// <param name="stop">Host 停机令牌。</param>
    /// <param name="invoke">执行器的单项处理流程，负责向原完成信号报告成功、取消或失败。</param>
    /// <returns>普通工作结束或等待中的工作已移交给本队列跟踪。</returns>
    internal async ValueTask DispatchAsync(Func<CancellationToken, Task> work, CancellationToken plan, CancellationToken stop,
        InvokeWork invoke) {
        if (!work.HasSingleTarget || work.Target is not WorkAdmission admission) {
            if (!_slots.Wait(0)) {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(plan, stop);
                try { await _slots.WaitAsync(linked.Token).ConfigureAwait(false); }
                catch (OperationCanceledException error) {
                    await invoke(_ => Task.FromException(error), error).ConfigureAwait(false);
                    return;
                }
            }
            try { await invoke(work, null).ConfigureAwait(false); }
            finally { _slots.Release(); }
            return;
        }
        var lifetime = CancellationTokenSource.CreateLinkedTokenSource(plan, stop);
        ValueTask<IDisposable> waiting;
        try { waiting = admission.Acquire(lifetime.Token); }
        catch (Exception error) {
            lifetime.Dispose();
            await invoke(_ => Task.FromException(error), error).ConfigureAwait(false);
            return;
        }
        var deferred = !waiting.IsCompleted;
        var task = ResumeAsync(admission, waiting, lifetime, invoke);
        if (!deferred) {
            await task.ConfigureAwait(false);
            return;
        }
        lock (_gate) _pending.Add(task);
        _ = task.ContinueWith(done => {
            _ = done.Exception;
            lock (_gate) _pending.Remove(done);
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    /// <summary>等待申请结果，资源错误通过原队列的失败和通知流程报告。迟到跳过也要归还资源。</summary>
    /// <param name="admission">分离后的申请与业务入口。</param>
    /// <param name="waiting">只消费一次的设备申请。</param>
    /// <param name="lifetime">连接 Host 停机和计划取消的令牌源。</param>
    /// <param name="invoke">负责单项收尾的执行器。</param>
    private async Task ResumeAsync(WorkAdmission admission, ValueTask<IDisposable> waiting,
        CancellationTokenSource lifetime, InvokeWork invoke) {
        using (lifetime) {
            IDisposable? lease = null;
            try {
                try {
                    lease = await waiting.ConfigureAwait(false);
                    await _slots.WaitAsync(lifetime.Token).ConfigureAwait(false);
                } catch (Exception error) {
                    await invoke(_ => Task.FromException(error), error).ConfigureAwait(false);
                    return;
                }
                // 在业务退出时就交接设备，避免通知通道满时阻塞下一次设备操作。
                async Task ExecuteAsync(CancellationToken token) {
                    try { await admission.Execute(token).ConfigureAwait(false); }
                    finally { Interlocked.Exchange(ref lease, null)?.Dispose(); }
                }
                try { await invoke(ExecuteAsync, null).ConfigureAwait(false); }
                finally { _slots.Release(); }
            } finally {
                // 迟到跳过、停机或取消时可能从未进入 ExecuteAsync。
                lease?.Dispose();
            }
        }
    }

    /// <summary>所有消费者退出后调用，不再有新申请，此时可以安全等待剩余工作。</summary>
    internal Task DrainAsync() {
        lock (_gate) return Task.WhenAll(_pending);
    }
}
