using Avalonia;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scaffold.Authorization.AuthorizationMapper;
using Scaffold.Common.Utils.LoggerUtils;
using Scaffold.Configuration;
using Scaffold.Configuration.Settings;
using Scaffold.DependencyInjection.Background;
using Scaffold.DependencyInjection.Build;
using Scaffold.DependencyInjection.Extensions;
using Scaffold.DependencyInjection.Shared;
using Scaffold.DiProvider.Attributes;
using Scaffold.Foundation.Views;
using Scaffold.Exceptions.GlobalException;
using Scaffold.Exceptions.TrackingTags;
using Scaffold.Foundation.Views.ComTray;
using Scaffold.Logger;
using Scaffold.Messenger;
using Scaffold.Mvvm.Desktops;
using Scaffold.Mvvm.Input;
using Scaffold.Resources;
using Scaffold.TaskManagementCenter;
using Scaffold.Mvvm.Module;
using Scaffold.Mvvm.Mvvm;

namespace ScaffoldStartup;

[UsingAutoModule]
public static class Program {
    [STAThread]
    static void Main(string[] args) {
        using var loggerFactory = MSDIExtensions.CreateLoggerFactory();
        var host = AvaloniaApp.CreateApplication<App>()
            .DetectionPreventOverOpening("1327916255@qq.com")
            .AddLoggerFactoryUtil(loggerFactory)
            .AddLogger(loggerFactory)
            // 先准备日志，再订阅未观察任务异常；后续模块无需重复注册。
            .AddTaskException()
            .AddStartupCommands(args)
            .AddDispatcherHelper()
            .AddMessenger()
            .AddBackgroundWork()
            .AddScaffoldQuartz()
            .AddScheduledTimeWork(maxConcurrency: 4, notificationConcurrency: 4, bufferMode: NotificationBufferMode.BoundedDropWrite)
            .AddConfiguration()
            // 任务中心从同一份 appSettings.json 读取可选的 TaskManagement 节。
            .AddTaskManagementCenter()
            .AddStartupSetting()
            .AddAuthorizationSetting()
            .AddAuthorizationMapperWithChildren(sp =>
                sp.GetRequiredService<IOptions<AuthorizationSetting>>().Value)
            .AddProjectModule(ModuleCollection.AddLocatorModules)
            .AddUsingModule()
            .AddSharedService()
            .BuildHostAndOpenChild();
        using var hostContext = host.Services.EnterHostContext();
        // Build 只构建根容器；StartAsync 才启动已注册的托管服务（后台队列和定点调度）。
        // 这里只等待服务启动，不等待后台任务结束；主线程接下来要运行 Avalonia 的消息循环。
        var hostStarted = false;
        try {
            host.StartAsync().GetAwaiter().GetResult();
            hostStarted = true;
            host.Services.BuildUsingModules()
            .UseModule()
            .UseDesktopToplevel()
            .BuildAvaloniaApp()
            // 应用实例就绪后，在 UI 线程绑定调度器异常回调，再继续恢复外观和初始化窗口。
            .AfterSetup(builder => builder.Instance!.TryGlobalAvalonia())
            .UseUserActionTracking(loggerFactory)
            .AfterSetup(_ => Scaffold.Foundation.Views.Models.AppearancePreferences.Restore())
            .UseStartup(Scaffold.Foundation.Views.Windows.LoginStartup.SelectView)
            .UseAppTrayIcon(LocalTrayIcon.GetPngPath(Path.Combine("Resources", "logo.png")),
                menu: new LocalNativeMenu())
            .UseAppNameBinding<LangSource>(LangSource.Instance, lang => lang.MainPage_Navigation_Brand)
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(args, ShutdownMode.OnMainWindowClose);
            // 窗口和桌面退出由 Avalonia 管理，因此这里不用 host.Run() 占用主线程。
        } finally {
            // 先停止后台服务，再异步释放模块子容器和根容器中的异步资源。
            try {
                if (hostStarted) host.StopAsync().GetAwaiter().GetResult();
            } finally {
                try { ((IAsyncDisposable)host).DisposeAsync().AsTask().GetAwaiter().GetResult(); }
                finally { DispatcherHelper.Reset(); }
            }
        }
    }
}
