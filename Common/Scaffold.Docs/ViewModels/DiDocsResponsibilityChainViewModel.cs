using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service]
[Description("任务责任链：从链头分派到执行者")]
[PageRouter<Control, DiDocsPage>(Target = "ResponsibilityChainDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DiDocsResponsibilityChainViewModel))]
public partial class DiDocsResponsibilityChainViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsResponsibilityChainViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DiDocsResponsibilityChainViewModel() { }

    public string PageTitle => "依赖注入文档";
    public string Breadcrumb => "开发文档  /  容器注册";
    public string Title => "任务责任链源码：谁选链头，谁连 Next，谁决定停止？";
    public string Summary => "从管理器里的一行 Invoke 往回追：它拿到的为什么是链头？再顺着 Next 往下看：是谁把两个执行者连在一起，又是谁决定只执行其中一个？以下摘录分别来自 Chain 目录和 ResponsibilityChainGenerator.cs。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("管理器只保存一个入口，不保存执行者列表", "ChainOfEnumTaskManager.cs。看 Execute 的方法体：没有循环，也没有按枚举查找。TExecute 是执行者公共类型，TParameter、TResult 和 TTypeEnum 把输入、返回值和任务枚举固定在同一套签名上。派生管理器把构造注入的对象赋给 ChainHeaderTasks；之后每次请求都交给这个对象。由此可知，如果注入第二个节点，基类不会回到第一个节点补执行。", """
            protected TExecute ChainHeaderTasks { get; set; }

            protected TResult Execute(TParameter parameter, TTypeEnum taskType) {
                return ChainHeaderTasks.Invoke(parameter, taskType);
            }
            """),
        new("两个接口把“调用节点”和“组装节点”分开", "IResponsibilityTask.cs（接口成员摘录）。IChainTask 只暴露 Invoke；IResponsibilityTask 才声明本节点的 ResponsibilityType 和可写的 Next。注意 Next 的类型是 IChainTask，而不是具体执行者：转发方只需知道怎样调用下一项，不需要知道它的类名。问号表示允许没有后继。SetIResponsibilityTask 的默认实现也只是给 Next 赋值，并不递归查找或追加到链尾。", """
            // IChainTask
            TResult Invoke(TParameter parameter, TTypeEnum taskType);

            // IResponsibilityTask
            TTypeEnum ResponsibilityType { get; }
            IChainTask<TParameter, TResult, TTypeEnum>? Next { get; set; }

            void SetIResponsibilityTask(IChainTask<TParameter, TResult, TTypeEnum> responsibilityTask) {
                Next = responsibilityTask;
            }
            """),
        new("特性是给编译器读的数据，不是执行业务的代码", "ChainManagerAttribute.cs 定义了两种不同的标记。类上的 ChainManager 保存任务枚举和执行者公共类型；生成器用它们核对管理器的泛型实参。构造函数上的 ChainConstructor 指出工厂应调用哪个构造函数。下面是后者的定义：ServiceType 用来归属到对应链，ServiceLifetime 和 ServiceKeyed 决定 DI 如何注册节点。这里没有任务枚举值，因此不能靠 ServiceKeyed 判断谁处理 Task2。另一个类特性 ResponsibilityLevel 只提供整数 Level，用于排序。", """
            [AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
            public class ChainConstructorAttribute : Attribute {
                public Type ServiceType { get; set; }
                public ServiceLifetime ServiceLifetime { get; set; } = ServiceLifetime.Transient;
                public string? ServiceKeyed { get; set; }
            }
            """),
        new("编译时：先排序，再检查管理器取的是不是第一项", "ResponsibilityChainGenerator.Generate。生成器在当前编译项目中收集带标记的类型，检查节点构造函数和 ServiceType，再把合法节点放入 steps。下方两句的顺序是关键：先按 Level 升序，同级按类型全名字序打破平局；然后把 ordered[0] 的类型和键交给校验函数。所以叫 Main 并不会成为链头。若调整 Level 导致首项变化，原来的注入键就可能触发 SDI034。另一个检查 SDI035 比较每个节点与管理器的生命周期，因为管理器会持有头部，头部又会持有后继。", """
            var ordered = steps.OrderBy(step => step.Level)
                .ThenBy(step => FullName(step.Constructor.ContainingType), StringComparer.Ordinal).ToArray();
            ValidateManagerInjection(output, manager, head, ordered[0].Constructor.ContainingType, ordered[0].ServiceKey,
                ordered.Select(step => step.Constructor.ContainingType).ToArray());
            """),
        new("解析时：工厂把容器中的后继写入当前节点", "ResponsibilityChainGenerator.Generate（生成工厂方法的源码）。下面的 next 是生成器拼出的 C# 表达式，不是运行中的节点。链尾生成 null，其余位置生成按下一项注册键取服务的调用。节点有显式键就用该键；没有显式键的后继用具体类型作为内部键，避免同一公共类型的多个节点混淆。生成器本身不创建执行者：直到容器调用工厂，才按标记的构造函数创建 node、通过接口写入 Next 并返回。无键链头仍可按公共类型直接注入。", """
            var next = index + 1 == ordered.Length ? "null" :
                $"ServiceProviderKeyedServiceExtensions.GetRequiredKeyedService<{headName}>(provider, {RegistrationKey(index + 1)})";
            source.AppendLine($"        private static {headName} Create{manager.Name}Chain{suffix}(global::System.IServiceProvider provider) {{")
                .AppendLine($"            var node = new {FullName(constructor.ContainingType)}({arguments});")
                .AppendLine($"            (({FullName(link)})node).Next = {next};")
                .AppendLine("            return node;").AppendLine("        }");
            """),
        new("调用时：两个 return 解释了为什么只执行一个 TaskAction", "CaseDemo/ExecuterDemoBase.cs。请求 Task2 到达负责 Task1 的节点时，第一个条件不成立，只有 Next.Invoke 被调用；参数和枚举原样传下去。到了负责 Task2 的节点，第一个 return 直接交回业务结果，后面的 Next 不再访问。因而排序决定“先问谁”，而不是“先执行谁”。最后的 NotImplementedException 也是这个示例基类自己的链尾策略，不是 DI 找不到服务，更不是生成器强制的行为。", """
            public ExecuteResult Invoke(ExecuteParameter parameter, ExecuteEnum taskType) {
                if (taskType == ResponsibilityType) {
                    return TaskAction(parameter);
                }

                if (Next is not null) {
                    return Next.Invoke(parameter, taskType);
                }

                throw new NotImplementedException();
            }
            """)
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}