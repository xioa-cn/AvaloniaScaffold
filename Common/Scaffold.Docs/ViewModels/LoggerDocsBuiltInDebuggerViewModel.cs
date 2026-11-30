using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("内置控制台日志")]
[PageRouter<Control, DiDocsPage>(Target = "LoggerDocsBuiltInDebugger", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(LoggerDocsBuiltInDebuggerViewModel))]
public partial class LoggerDocsBuiltInDebuggerViewModel : ViewModelBase, IDocsArticle, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(LoggerDocsBuiltInDebuggerViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public LoggerDocsBuiltInDebuggerViewModel() { }

    public string PageTitle => "日志文档";
    public string Breadcrumb => $"开发文档  /  日志  /  {Title}";
    public string Title => "内置控制台日志";
    public string Summary => "业务类用 ILogger<T> 写日志，使用者在主窗口按 Ctrl+D 查看实时输出。这个窗口是独立的桌面终端，不是需要放进 AXAML 的控件；不开窗口，业务代码也可以正常记录日志。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("打开窗口，验证第一条日志", "用超级用户登录，让应用主窗口获得焦点，只按 Ctrl+D，再执行一次会写日志的操作。MainWindow 检查的是 Online.Shared.IsSuperuser（当前按账号 xioa 判断），不是角色等级；其他账号按键不会弹窗。重复按键会复用已打开的终端。关闭日志窗口不会退出主程序，后续控制台日志恢复到原标准输出。"),
        new("在业务类或 ViewModel 中写日志", "让容器创建这个类，通过构造函数接收 ILogger<当前类型>。已有 ViewModel 只需给原构造函数增加这个参数，不必自己创建 LoggerFactory。用命名占位符传业务数据；捕获异常时把异常对象作为第一个参数，这样能看到堆栈，而不只是错误消息。下面的方法可在导入文件时调用。",
            """
            using System.IO;
            using Microsoft.Extensions.Logging;

            public sealed class ImportService(ILogger<ImportService> logger) {
                public string Read(string path) {
                    logger.LogInformation("开始读取 {Path}", path);
                    try {
                        var text = File.ReadAllText(path);
                        logger.LogDebug("已读取 {Length} 个字符", text.Length);
                        return text;
                    } catch (IOException error) {
                        logger.LogError(error, "读取 {Path} 失败", path);
                        throw;
                    }
                }
            }
            """),
        new("选择日志等级，读懂一行输出", "LogTrace（TRACE，灰）用于逐步跟踪；LogDebug（DEBUG，青）用于调试变量和分支；LogInformation（INFO，白）记录正常业务节点；LogWarning（WARN，黄）表示有异常情况但仍能继续；LogError（ERROR，红）表示本次操作失败；LogCritical（FATAL，深红）用于应用或核心服务无法继续的故障。等级本身不会终止程序。每行显示本地时间、等级、消息；多行异常也逐行加前缀，不显示类别、EventId 或作用域。颜色取决于终端。",
            "[2026-11-30 10:15:02.147] [INFO   ] 开始读取 orders.csv", "Text"),
        new("控制台和日志文件：该选哪个？", "普通 ILogger<T> 交给默认控制台和文件两个提供程序，各自按过滤配置输出。只想临时看诊断值，不想落盘，注入 LogChannels<T> 并使用 ConsoleOnly；只需要文件记录则使用 FileOnly。在文件日志设置里调整级别，不等于调整控制台级别。",
            """
            using Microsoft.Extensions.Logging;
            using Scaffold.Logger;

            public sealed class ImportDiagnostics(LogChannels<ImportDiagnostics> channels) {
                public void ReportProgress(int rows) =>
                    channels.ConsoleOnly.LogDebug("已解析 {Rows} 行", rows);

                public void RecordResult(int rows) =>
                    channels.FileOnly.LogInformation("导入完成，共 {Rows} 行", rows);
            }
            """),
        new("什么时候注册？启动阶段怎么写？", "ScaffoldStartup/Program.cs 的 Main 先调用 MSDIExtensions.CreateLoggerFactory()，此时应用容器尚未构建。工厂默认启用 Scaffold 彩色控制台和文件输出，工厂最低等级为 Trace。AddLoggerFactoryUtil 保存工厂并创建 Startup 分类，立即写入“开始初始化应用”。接着 AddLogger 把同一个工厂注册到根容器，必须在 AddSharedService 之前；模块子容器共享工厂，不需要再次 AddLogging。业务类优先注入 ILogger<T>，启动阶段没有可注入的类时才从工厂创建日志器。",
            """
            using var loggerFactory = MSDIExtensions.CreateLoggerFactory();
            var startup = loggerFactory.CreateLogger("Startup");
            startup.LogInformation("准备加载模块");
            """),
        new("从自己的菜单或按钮打开", "项目入口在 MainWindow.axaml.cs 的 OnLogConsoleShortcut。CheckDebugger.OpenConsole() 是同步方法，只负责打开窗口，不校验账号；自定义入口应保留相同的权限检查。用 Task.Run 等待终端就绪，避免卡住 UI；返回 false 时提示没有可用终端。主窗口还用 _openingLogConsole 防止重复触发，并将打开异常显示为错误通知。下面是按钮命令可调用的方法。",
            """
            using Microsoft.Extensions.Logging;
            using Scaffold.Authorization.Utils;
            using Scaffold.Logger.Cmd;

            async Task OpenLogWindowAsync(ILogger logger) {
                if (!Online.Shared.IsSuperuser) return;
                if (!await Task.Run(CheckDebugger.OpenConsole))
                    logger.LogWarning("未找到可用的日志终端");
            }
            """),
        new("为什么启动时有时不弹窗？", "Windows 下，初始化时如果识别到 Visual Studio，会使用现有控制台，没有才尝试打开；Rider 通常在运行窗口捕获标准输出，不另弹窗口。直接启动桌面应用也不要求自动弹窗。Linux 和 macOS 启动时保留原终端或 IDE 输出；手动打开时，Linux 需要图形会话和可用的终端程序，macOS 使用 Terminal，Windows 使用独立的控制台宿主和 PowerShell。"),
        new("窗口打开了，却看不到消息", "先在窗口打开后重新触发操作：窗口只接收后续控制台日志，不回放启动历史；需要历史时查看当时实际写入的文件日志。若仍为空，先用普通 ILogger<T>.LogInformation 写一条已知消息，确认没有误用 FileOnly，再检查工厂过滤规则和控制台提供程序是否仍然注册。独立窗口不接管全局标准输出，Console.WriteLine 不会被转发；也不需要打开 Avalonia 开发者工具。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}