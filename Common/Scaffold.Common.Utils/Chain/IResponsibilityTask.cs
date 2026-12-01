namespace Scaffold.Common.Utils.Chain;

/// <summary>
/// 执行者 Next处理器能力
/// </summary>
public interface IResponsibilityTask<TParameter, TResult, TTypeEnum> where TTypeEnum : Enum {
    TTypeEnum ResponsibilityType { get; }

    IChainTask<TParameter, TResult, TTypeEnum>? Next { get; set; }

    void SetIResponsibilityTask(IChainTask<TParameter, TResult, TTypeEnum> responsibilityTask) {
        Next = responsibilityTask;
    }
}

public interface IChainTask<in TParameter, out TResult, in TTypeEnum> where TTypeEnum : Enum {
    TResult Invoke(TParameter parameter, TTypeEnum taskType);
}