using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("内置 NLog 文件日志")]
[PageRouter<Control, DiDocsPage>(Target = "LoggerDocsNLog", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(LoggerDocsNLogViewModel))]
public partial class LoggerDocsNLogViewModel : ViewModelBase, IDocsArticle, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(LoggerDocsNLogViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public LoggerDocsNLogViewModel() { }

    public string PageTitle => "日志文档";
    public string Title => "内置 NLog 文件日志";
    public string Breadcrumb => $"开发文档  /  日志  /  {Title}";
    public string Summary => "需要在应用退出后追查一次操作，用文件日志，不必打开控制台。默认从 Info 级别开始写到应用运行目录下的 logs/application.log。下面从写入第一条日志开始，说明怎么找到文件、为单个模块开启调试，以及控制归档和磁盘占用。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("在业务类里写入并找到第一条日志", "让容器创建服务或 ViewModel，在构造函数接收 ILogger<当前类型>。下面的服务在导入完成时记录批次号和行数；打开 logs/application.log 并搜索批次号即可验证。默认的 Detailed 格式还会显示类别，例如 Demo.Import.ImportReport。异常要传异常对象，而不是只传 error.Message，才能保留堆栈。",
            """
            using Microsoft.Extensions.Logging;

            namespace Demo.Import;

            public sealed class ImportReport(ILogger<ImportReport> logger) {
                public void Completed(string batchId, int rows) =>
                    logger.LogInformation("批次 {BatchId} 已导入 {Rows} 行", batchId, rows);

                public void Failed(string batchId, Exception error) =>
                    logger.LogError(error, "批次 {BatchId} 导入失败", batchId);
            }
            """),
        new("只写文件，还是同时输出到控制台？", "普通 ILogger<T> 把同一事件交给两个提供程序，各按自己的级别过滤。只需落盘时注入 Scaffold.Logger.LogChannels<T>，用 FileOnly；临时调试不想留下文件时用 ConsoleOnly。FileOnly 并不绕过文件级别过滤，例如默认配置仍不会写入 Debug。",
            """
            public sealed class ImportDiagnostics(Scaffold.Logger.LogChannels<ImportDiagnostics> logs) {
                public void Record(string batchId) =>
                    logs.FileOnly.LogInformation("归档批次 {BatchId}", batchId);
            }
            """),
        new("何时接入 NLog？模块需要注册吗？", "ScaffoldStartup/Program.cs 在构建应用容器前调用 MSDIExtensions.CreateLoggerFactory()。默认配置调用 AddScaffoldFileLogging()，读取文件设置，并给 NLogLoggerProvider 配置独立的 NLog.LogFactory。AddLoggerFactoryUtil 随后就能写 Startup 日志；AddLogger 将同一工厂共享给根容器和模块。业务模块不用再注册 NLog、创建 NLog.config 或调用全局 LogManager。"),
        new("从设置页修改，何时生效？", "超级用户进入“设置 → 日志设置”，修改目录、最低等级或归档选项后保存，并重启应用。保存写入 AppContext.BaseDirectory 下的 settings/nlog.json；重新加载只是把磁盘配置读回表单，不会重建正在使用的日志工厂。相对日志目录以 AppContext.BaseDirectory 为基准，不是解决方案目录；安装目录不可写时，选择当前用户有写权限的绝对路径。"),
        new("完整的默认配置", "以下是所有设置的默认值。配置文件不存在时直接用默认值；启动时遇到无法读取、格式错误或未通过校验的配置，会发出 Trace 警告并回退到默认值。手工编辑时保留字段名与级别的大小写。",
            """
            {
              "Directory": "logs",
              "MinimumLevel": "Info",
              "ArchiveMiB": 10,
              "RetainDays": 30,
              "DailyNumberedFiles": false,
              "SeparateErrors": false,
              "SplitByLevel": false,
              "Format": "Detailed",
              "ModuleLevels": {},
              "AsyncWrites": false,
              "QueueLimit": 10000,
              "DiscardOnOverflow": false
            }
            """, "JSON"),
        new("只给一个模块开 Debug", "文件级别从低到高为 Trace、Debug、Info、Warn、Error、Fatal，阈值包含本级。ILogger 的 Information、Warning、Critical 分别对应 Info、Warn、Fatal。设置页的模块规则每行写一条“日志类别=级别”，不写通配符。匹配类别本身和点号分隔的下级类别，更具体的规则优先，也适用于 FileOnly。下面让 Demo.Import.ImportReport 的 Debug 落盘，而 Demo.Import.Parser 只保留 Warn 及以上；其他类别沿用全局阈值。",
            """
            Demo.Import=Debug
            Demo.Import.Parser=Warn
            """, "Text"),
        new("怎么分卷，错误写到哪个文件？", "默认活动文件为 logs/application.log，按天或大小归档。开启 DailyNumberedFiles 后改用日期目录和数字分卷，例如 logs/20261130/1.log，下一卷为 2.log；再开启 SplitByLevel 才会按 trace、debug、info、warning、error、fatal 分目录，各自编号。SeparateErrors 是额外复制：通过过滤的 Error 和 Fatal 仍写主日志，同时写入 error.log。普通模式的副本在日志根目录，日期模式在当天目录，不在 error 子目录。ArchiveMiB 范围为 1–1024，RetainDays 为 1–3650。日期编号模式在首次写入当天目录时检查过期目录，只清理框架标记的日志；不要将业务文件放进这些目录。"),
        new("选哪种格式？", "人工阅读且只关心消息时用 Simple：含时间、级别、消息和异常。按业务类排查时保留默认 Detailed：比 Simple 多一个日志类别。要按批次号检索或由程序采集时用 Json：每条事件含 timestamp、level、category、message、exception、properties 等字段。第一节示例中的 BatchId、Rows 使用命名占位符，可作为事件属性保留；直接拼接字符串则没有这两个独立字段。"),
        new("异步写入和队列满时的取舍", "AsyncWrites 默认关闭。开启后文件输出使用异步队列；QueueLimit 是队列容量，允许 1–1000000。队列满且 DiscardOnOverflow 为 false 时，写日志的调用会等待空位；改为 true 时允许丢弃溢出的事件。不能接受漏记时不要开启丢弃；异步调用返回也不代表事件已经写入磁盘。"),
        new("控制台有，文件没有：按什么顺序查？", "先用普通 ILogger<T>.LogInformation 写一条带唯一批次号的消息，排除 ConsoleOnly 和默认过滤 Debug 的影响。再检查该类别有没有更严格的模块规则、改配置后是否重启。最后按实际分卷方式找文件，确认目录可写。如果只有高峰期缺少部分事件，检查是否同时启用了异步写入和队列满时丢弃。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
