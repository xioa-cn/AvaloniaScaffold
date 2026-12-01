using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;

namespace Scaffold.Common.Utils.Chain.CaseDemo;

[Service]
[ChainManager(typeof(ExecuteEnum),typeof(ExecuterDemoBase))]
public class ExecuterDemoManager : ChainOfEnumTaskManager<ExecuterDemoBase, ExecuteParameter, ExecuteResult, ExecuteEnum> {
    [ScaffoldConstructor(ServiceLifetime = ServiceLifetime.Singleton)]
    public ExecuterDemoManager([FromKeyedServices("Main")] ExecuterDemoBase executerDemoBase) {
        ChainHeaderTasks = executerDemoBase;
    }
}