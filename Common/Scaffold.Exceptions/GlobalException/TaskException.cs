using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Exceptions.GlobalException;

/// <summary>监听任务调度器报告的未观察异常，作为业务代码未观察任务失败时的诊断兜底。</summary>
public static class TaskException {
    /// <summary>保护订阅状态，防止多个模块并发初始化时重复绑定静态事件。</summary>
    private static readonly object SubscriptionLock = new();
    /// <summary>标识是否已注册回调；与服务集合实例无关，读写均由 SubscriptionLock 保护。</summary>
    private static bool subscribed;

    /// <summary>注册一次应用级任务异常监听，不向依赖注入容器添加服务。</summary>
    /// <param name="serviceCollection">用于继续配置应用的服务集合。</param>
    /// <returns>传入的服务集合，以便继续链式注册。</returns>
    /// <exception cref="ArgumentNullException"><paramref name="serviceCollection"/> 为 null。</exception>
    /// <remarks>事件与垃圾回收时机有关，不保证任务失败时立即触发，不能代替业务代码中的 await 和异常处理。</remarks>
    public static IServiceCollection AddTaskException(this IServiceCollection serviceCollection) {
        ArgumentNullException.ThrowIfNull(serviceCollection);
        lock (SubscriptionLock) {
            if (!subscribed) {
                TaskScheduler.UnobservedTaskException += OnUnobservedException;
                subscribed = true;
            }
        }
        return serviceCollection;
    }

    /// <summary>先尝试记录完整的聚合异常，再将异常标记为已观察；这不会改变任务的失败状态。</summary>
    /// <param name="sender">引发此次未观察异常通知的任务。</param>
    /// <param name="args">携带聚合异常，并提供将其标记为已观察的事件参数。</param>
    private static void OnUnobservedException(object? sender, UnobservedTaskExceptionEventArgs args) {
        GlobalException.Report("TaskScheduler.UnobservedTaskException", args.Exception);
        args.SetObserved();
    }
}