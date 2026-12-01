using Microsoft.Extensions.DependencyInjection;

namespace Scaffold.Common.Utils.Chain.CaseDemo;

[ResponsibilityLevel(Level = 1)]
[method: ChainConstructor(ServiceType = typeof(ExecuterDemoBase),
    ServiceLifetime = ServiceLifetime.Singleton, ServiceKeyed = "Main")]
public class ExecuterDemo1() : ExecuterDemoBase(ExecuteEnum.Task1) {
    protected override ExecuteResult TaskAction(ExecuteParameter parameter) {
        Console.WriteLine("ExecuterDemo1 Task");
        return new ExecuteResult();
    }
}

[ResponsibilityLevel(Level = 2)]
[method: ChainConstructor(ServiceType = typeof(ExecuterDemoBase), 
    ServiceLifetime = ServiceLifetime.Singleton, ServiceKeyed = "Executer")]
public class ExecuterDemo2() : ExecuterDemoBase(ExecuteEnum.Task2) {
    protected override ExecuteResult TaskAction(ExecuteParameter parameter) {
        Console.WriteLine("ExecuterDemo2 Task");
        return new ExecuteResult();
    }
}