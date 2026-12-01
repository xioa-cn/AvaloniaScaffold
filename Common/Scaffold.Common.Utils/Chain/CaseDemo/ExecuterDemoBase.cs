namespace Scaffold.Common.Utils.Chain.CaseDemo;

public abstract class ExecuterDemoBase : IChainTask<ExecuteParameter, ExecuteResult, ExecuteEnum>,
    IResponsibilityTask<ExecuteParameter, ExecuteResult, ExecuteEnum> {
    protected ExecuterDemoBase(ExecuteEnum responsibilityType) {
        ResponsibilityType = responsibilityType;
    }

    public ExecuteResult Invoke(ExecuteParameter parameter, ExecuteEnum taskType) {
        if (taskType == ResponsibilityType) {
            return TaskAction(parameter);
        }

        if (Next is not null) {
            return Next.Invoke(parameter, taskType);
        }

        throw new NotImplementedException();
    }

    protected abstract ExecuteResult TaskAction(ExecuteParameter parameter);

    public ExecuteEnum ResponsibilityType { get; set; }
    public IChainTask<ExecuteParameter, ExecuteResult, ExecuteEnum>? Next { get; set; }
}