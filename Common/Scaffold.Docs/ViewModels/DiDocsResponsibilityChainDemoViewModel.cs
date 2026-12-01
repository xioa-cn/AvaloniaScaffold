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
[Description("任务责任链 Demo：从 Main 链头派发任务")]
[PageRouter<Control, DiDocsPage>(Target = "ResponsibilityChainDemoDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(DiDocsResponsibilityChainDemoViewModel))]
public partial class DiDocsResponsibilityChainDemoViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(DiDocsResponsibilityChainDemoViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public DiDocsResponsibilityChainDemoViewModel() { }

    public string PageTitle => "依赖注入文档";
    public string Breadcrumb => "开发文档  /  容器注册";
    public string Title => "任务责任链 Demo：从 Main 链头派发任务";
    public string Summary => "从零写一条文本任务链：一个节点去空格，一个节点统计长度。通过管理器请求同一段文本，观察为什么计数时不会先去空格。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("1 · 定义任务和执行者基类", "下面从零写一个与 CaseDemo 同结构的例子。在引用 Scaffold.Common.Utils 并启用 Scaffold.DiProvider.Gen 分析器的控制台项目中，将类型声明放在 Program.cs 以外的文件。这里直接用 string 作输入和结果。下面的 global using 只写一次。",
            """
            global using System;
            global using Microsoft.Extensions.DependencyInjection;
            global using Scaffold.Common.Utils.Chain;
            global using Scaffold.DiProvider.Attributes;
            global using Scaffold.DiProvider.Gen;

            public enum DemoTask { Task1, Task2 }

            public abstract class DemoExecutor(DemoTask kind) :
                IChainTask<string, string, DemoTask>, IResponsibilityTask<string, string, DemoTask> {
                public DemoTask ResponsibilityType { get; } = kind;
                public IChainTask<string, string, DemoTask>? Next { get; set; }

                public string Invoke(string input, DemoTask task) {
                    if (task == ResponsibilityType) return TaskAction(input);
                    if (Next is not null) return Next.Invoke(input, task);
                    throw new NotSupportedException($"没有执行者处理 {task}");
                }

                protected abstract string TaskAction(string input);
            }
            """),
        new("2 · 编写两个执行者", "第一个节点处理 Task1（去掉首尾空格），第二个处理 Task2（统计原文长度）。两者都用公共类型 DemoExecutor 注册，默认生命周期是 Transient。Main 是链头的容器键，并不是任务名。",
            """
            [ResponsibilityLevel(Level = 1)]
            [method: ChainConstructor(ServiceType = typeof(DemoExecutor), ServiceKeyed = "Main")]
            public sealed class TrimExecutor() : DemoExecutor(DemoTask.Task1) {
                protected override string TaskAction(string input) => input.Trim();
            }

            [ResponsibilityLevel(Level = 2)]
            [method: ChainConstructor(ServiceType = typeof(DemoExecutor))]
            public sealed class CountExecutor() : DemoExecutor(DemoTask.Task2) {
                protected override string TaskAction(string input) => input.Length.ToString();
            }
            """),
        new("3 · 编写管理器", "管理器和两个节点都使用默认的 Transient。构造函数按 Main 键接收链头。基类的 Execute 是 protected，因此这里公开 Run，让业务调用方只依赖管理器。",
            """
            [Service]
            [ChainManager(typeof(DemoTask), typeof(DemoExecutor))]
            public sealed class DemoTaskManager : ChainOfEnumTaskManager<DemoExecutor, string, string, DemoTask> {
                [ScaffoldConstructor]
                public DemoTaskManager([FromKeyedServices("Main")] DemoExecutor head) {
                    ChainHeaderTasks = head;
                }

                public string Run(string input, DemoTask task) => Execute(input, task);
            }
            """),
        new("4 · 从管理器发起请求", "把下面这段放在 Program.cs。输入在 A 两侧各有两个空格。Task2 的结果是 5 而不是 1：第一个节点只转发，没有先裁剪输入。Task1 则直接在链头返回，输出 [A]。",
            """
            var services = new ServiceCollection();
            services.AddDemoTaskManager();
            using var provider = services.BuildServiceProvider();
            var manager = provider.GetRequiredService<DemoTaskManager>();
            const string input = "  A  ";
            Console.WriteLine(manager.Run(input, DemoTask.Task2));
            Console.WriteLine($"[{manager.Run(input, DemoTask.Task1)}]");
            """),
        new("对照：直接运行仓库中的 CaseDemo", """
            在引用 Scaffold.Common.Utils 的控制台项目中运行下面的代码。ExecuterDemo1（Level 1，键 Main）处理 Task1；ExecuterDemo2（Level 2，键 Executer）处理 Task2。两个节点和管理器都是 Singleton。管理器注入的是 Main 链头，而不是第二个节点。

            示例管理器的 Execute 是 protected，因此这里从容器取同一个链头并调用 Invoke。第一次调用会跳过第一个节点，输出“ExecuterDemo2 Task”；第二次在链头命中，输出“ExecuterDemo1 Task”。若传入未定义的枚举值，两项都不匹配，示例会在链尾抛出 NotImplementedException。
            """,
            """
            using Microsoft.Extensions.DependencyInjection;
            using Scaffold.Common.Utils.Chain.CaseDemo;

            var services = new ServiceCollection();
            services.AddExecuterDemoManager();
            using var provider = services.BuildServiceProvider();

            _ = provider.GetRequiredService<ExecuterDemoManager>();
            var head = provider.GetRequiredKeyedService<ExecuterDemoBase>("Main");
            var input = new ExecuteParameter();
            head.Invoke(input, ExecuteEnum.Task2);
            head.Invoke(input, ExecuteEnum.Task1);
            """)
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}