namespace Scaffold.Common.Utils.Chain;

/// <summary>
/// 链条管理基类
/// </summary>
/// <typeparam name="TExecute">执行者类型</typeparam>
/// <typeparam name="TTypeEnum">执行枚举</typeparam>
/// <typeparam name="TParameter">执行参数</typeparam>
/// <typeparam name="TResult">结果</typeparam>
public abstract class ChainOfEnumTaskManager<TExecute, TParameter, TResult, TTypeEnum>
    where TExecute : IChainTask<TParameter, TResult, TTypeEnum>, IResponsibilityTask<TParameter, TResult, TTypeEnum>
    where TTypeEnum : Enum {
    protected TExecute ChainHeaderTasks { get; set; }

    protected TResult Execute(TParameter parameter, TTypeEnum taskType) {
        return ChainHeaderTasks.Invoke(parameter, taskType);
    }
}