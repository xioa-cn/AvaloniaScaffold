using Avalonia;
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
using Scaffold.Mvvm.Desktops;
using Scaffold.Mvvm.Input;
using Scaffold.Resources;
using Scaffold.Mvvm.Module;
using Scaffold.Mvvm.Mvvm;

namespace ScaffoldStartup;

[UsingAutoModule]
public static class Program {
    [STAThread]
    static void Main(string[] args) {
        using var loggerFactory = MSDIExtensions.CreateLoggerFactory();
        AvaloniaApp.CreateApplication<App>()
            .DetectionPreventOverOpening("1327916255@qq.com")
            .AddLoggerFactoryUtil(loggerFactory)
            .AddLogger(loggerFactory)
            // 先准备日志，再订阅未观察任务异常；后续模块无需重复注册。
            .AddTaskException()
            .AddStartupCommands(args)
            .UseBackgroundWork()
            .AddConfiguration()
            .AddStartupSetting()
            .AddAuthorizationSetting()
            .AddAuthorizationMapperWithChildren(sp =>
                sp.GetRequiredService<IOptions<AuthorizationSetting>>().Value)
            .AddProjectModule(ModuleCollection.AddLocatorModules)
            .AddUsingModule()
            .AddSharedService()
            .BuildServiceProviderAndOpenChild()
            .BuildUsingModules()
            .UseModule()
            .UseDesktopToplevel()
            .BuildAvaloniaApp()
            // 应用实例就绪后，在 UI 线程绑定调度器异常回调，再继续恢复外观和初始化窗口。
            .AfterSetup(builder => builder.Instance!.TryGlobalAvalonia())
            .UseUserActionTracking(loggerFactory)
            .AfterSetup(_ => Scaffold.Foundation.Views.Models.AppearancePreferences.Restore())
            .UseStartup(Scaffold.Foundation.Views.Windows.LoginStartup.SelectView)
            .UseAppTrayIcon(LocalTrayIcon.GetPngPath(Path.Combine("Resources", "logo.png")), menu: new LocalNativeMenu())
            .UseAppNameBinding<LangSource>(LangSource.Instance,lang => lang.MainPage_Navigation_Brand)
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}