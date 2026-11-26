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
[Description("目标平台判断：运行系统、编译目标与宿主能力")]
[PageRouter<Control, DiDocsPage>(Target = "PlatformDetectionDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsPlatformDetectionViewModel))]
public partial class MvvmDocsPlatformDetectionViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsPlatformDetectionViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsPlatformDetectionViewModel() { }

    public string PageTitle => "MVVM 文档";
    public string Breadcrumb => "开发文档  /  MVVM  /  目标平台判断";
    public string Title => "目标平台判断：运行系统、编译目标与宿主能力";
    public string Summary => "调用 Win32 前要问“正在什么系统运行”，引用某个平台 SDK 时要问“正在为什么目标编译”，打开文件夹前则应问“当前宿主能不能选文件夹”。这三个问题不能用同一个 IsWindows 回答。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("C#：判断当前进程的运行平台", "共享 VM 或服务可以直接调用 System.OperatingSystem 的静态方法，不需要传窗口、VM 或平台名称。下面的方法可用于显示诊断信息。浏览器指运行在浏览器中的应用，不代表浏览器所在计算机的桌面系统。项目里的 LoginViewModel.CanRemember 就是用 IsWindows() 决定是否提供当前的记住登录功能。",
            """
            static string GetPlatformName() {
                if (OperatingSystem.IsBrowser()) return "浏览器";
                if (OperatingSystem.IsAndroid()) return "Android";
                if (OperatingSystem.IsIOS()) return "iOS";
                if (OperatingSystem.IsWindows()) return "Windows";
                if (OperatingSystem.IsMacOS()) return "macOS";
                if (OperatingSystem.IsLinux()) return "Linux";
                return "其他平台";
            }
            """),
        new("Windows 版本和原生句柄要分别检查", "CornerNotification 使用 IsWindowsVersionAtLeast(10, 0, 22000) 决定圆角大小。三个数字是最低主版本、次版本和内部版本号；不是只匹配这个版本，在非 Windows 系统也不会命中。调用原生窗口接口时，系统相符仍不保证当前已有 HWND。Win32ResizeBounds 同时检查系统和句柄类型，适合用作原生互操作的入口保护。",
            """
            var radius = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) ? 12 : 0;

            static bool HasWin32Window(Window window) =>
                OperatingSystem.IsWindows() &&
                window.TryGetPlatformHandle() is { HandleDescriptor: "HWND" } handle &&
                handle.Handle != 0;
            """),
        new("AXAML：只改界面属性时使用 OnPlatform", "只是按平台调整提示、字号或间距时，不必为每个差异在 VM 添加属性。OnPlatform 在 Windows、macOS、Linux、Android、iOS 或 Browser 分支中选值，Default 为未列出的情况提供回退。若区别是桌面和移动设备的布局而不是具体系统，用 OnFormFactor；若要随窗口宽度变化，则不应使用固定的平台分支。",
            """
            <TextBlock Text="{OnPlatform Default='选择文件', Android='点按选择文件', iOS='点按选择文件'}" />
            """, "XML"),
        new("编译目标：什么时候才用条件编译", "如果一段代码引用了只有特定平台目标才提供的类型，应在平台项目里实现，或在多目标项目用 #if 分开编译。运行时 if 不能解决编译器找不到类型的问题。Scaffold.Docs 的目标是 net10.0；只是在 Windows 电脑上编译它，或者选择 win-x64 发布，并不等于把目标框架改成 net10.0-windows。不要用 WINDOWS 编译符号来推断一个通用程序集最后运行在哪里。",
            """
            #if WINDOWS
            const string buildTarget = "为 Windows 平台目标编译";
            #elif ANDROID
            const string buildTarget = "为 Android 平台目标编译";
            #else
            const string buildTarget = "其他编译目标";
            #endif
            """),
        new("宿主能力：不要用 IsWindows 代替 CanPickFolder", "要取得桌面主窗口，判断的是 Avalonia 生命周期。要让用户选择目录，判断的是该页面所属 TopLevel 的 StorageProvider。项目中 MainPageViewModel.IsDesktop 使用前者，LoggerSettingsPage 使用后者。这样能在支持选择目录的非 Windows 宿主上提供功能，也能在页面尚未挂载时安全退出。",
            """
            bool desktop = Application.Current?.ApplicationLifetime is
                Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime;

            static async Task ChooseFolderAsync(Control page) {
                if (TopLevel.GetTopLevel(page)?.StorageProvider is not { CanPickFolder: true } storage)
                    return;

                var folders = await storage.OpenFolderPickerAsync(
                    new Avalonia.Platform.Storage.FolderPickerOpenOptions { Title = "选择日志目录" });
                if (folders.Count > 0) Console.WriteLine(folders[0].Name);
            }
            """)
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
