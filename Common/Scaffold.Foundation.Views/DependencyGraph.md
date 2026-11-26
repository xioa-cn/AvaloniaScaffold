> 本文件由代码生成器 `DependencyGraphGenerator` 自动生成，请勿手动修改。

# 容器依赖清单：Scaffold.Foundation.Views

来源：无标记为手写；✓ 为生成扩展有调用点；○ 为未发现调用点。仅统计本项目，不代表运行时已执行。

## 名称简写

- N1：`Scaffold.Foundation.Views.Windows`
- N2：`Scaffold.Foundation.Views.FoundationModule`
- N3：`Scaffold.Foundation.Views.ViewModels`
- N4：`Microsoft.Extensions.DependencyInjection.`<br>`GeneratedScaffoldFoundationViewsServiceCollection`<br>`Extensions`
- N5：`Avalonia.Controls`
- N6：`Scaffold.Foundation.Views.`<br>`FoundationModuleRouteExtensions`

## 容器服务（34 条）

| 实现 / 工厂 | 服务 | 注册方式 | 键 | 来源 |
| --- | --- | --- | --- | --- |
| `N1.AboutPage` | `N5.Control` | `AddKeyedTransient` | `AboutPage` | `N4.AddAboutPage` ✓ |
| `N1.AuthPage` | `N5.Control` | `AddKeyedTransient` | `AuthPage` | `N4.AddAuthPage` ✓ |
| `N1.BtnAuthDemoPage` | `N5.Control` | `AddKeyedTransient` | `BtnAuthDemoPage` | `N4.AddBtnAuthDemoPage` ✓ |
| `N1.BtnAuthPage` | `N5.Control` | `AddKeyedTransient` | `BtnAuthPage` | `N4.AddBtnAuthPage` ✓ |
| `N1.LanguageSettings` | `N5.Control` | `AddKeyedTransient` | `LanguageSettings` | `N4.AddLanguageSettings` ✓ |
| `N1.LoggerSettingsPage` | `N5.Control` | `AddKeyedTransient` | `LoggerSettingsPage` | `N4.AddLoggerSettingsPage` ✓ |
| `N1.LoginPage` | `N5.Control` | `AddKeyedTransient` | `LoginPage` | `N4.AddLoginPage` ✓ |
| `N1.LoginWorkspaceHost` | 自身 | `AddTransient` | `—` | `N4.AddLoginWorkspaceHost` ✓ |
| `N1.MainPage` | `N5.Control` | `AddKeyedTransient` | `MainPage` | `N4.AddMainPage` ✓ |
| `N1.MainWindow` | `N5.Window` | `AddKeyedTransient` | `MainWindow` | `N4.AddMainWindow` ✓ |
| `N1.ModulePage` | `N5.Control` | `AddKeyedTransient` | `ModulePage` | `N4.AddModulePage` ✓ |
| `N1.NotificationsPage` | `N5.Control` | `AddKeyedTransient` | `NotificationsPage` | `N4.AddNotificationsPage` ✓ |
| `N1.ProfilePage` | `N5.Control` | `AddKeyedTransient` | `ProfilePage` | `N4.AddProfilePage` ✓ |
| `N1.RoutePage` | `N5.Control` | `AddKeyedTransient` | `RoutePage` | `N4.AddRoutePage` ✓ |
| `N1.SettingsAuthPage` | `N5.Control` | `AddKeyedTransient` | `SettingsAuthPage` | `N4.AddSettingsAuthPage` ✓ |
| `N1.ThemesSettings` | `N5.Control` | `AddKeyedTransient` | `ThemesSettings` | `N4.AddThemesSettings` ✓ |
| `N1.UserPage` | `N5.Control` | `AddKeyedTransient` | `UserPage` | `N4.AddUserPage` ✓ |
| `N1.Welcome` | `N5.Control` | `AddKeyedSingleton` | `Welcome` | `N4.AddWelcome` ✓ |
| `N3.AuthViewModel` | 自身 | `AddKeyedTransient` | `AuthViewModel` | `N4.AddAuthViewModel` ✓ |
| `N3.BtnAuthDemoViewModel` | 自身 | `AddKeyedTransient` | `BtnAuthDemoViewModel` | `N4.AddBtnAuthDemoViewModel` ✓ |
| `N3.BtnAuthViewModel` | 自身 | `AddKeyedTransient` | `BtnAuthViewModel` | `N4.AddBtnAuthViewModel` ✓ |
| `N3.LoggerSettingsViewModel` | 自身 | `AddKeyedTransient` | `LoggerSettingsViewModel` | `N4.AddLoggerSettingsViewModel` ✓ |
| `N3.LoginViewModel` | 自身 | `AddKeyedTransient` | `LoginViewModel` | `N4.AddLoginViewModel` ✓ |
| `N3.MainPageViewModel` | 自身 | `AddKeyedSingleton` | `MainPageViewModel` | `N4.AddMainPageViewModel` ✓ |
| `N3.MainViewModel` | 自身 | `AddKeyedSingleton` | `Main` | `N4.AddMainViewModel` ✓ |
| `N3.ModulePageViewModel` | 自身 | `AddKeyedTransient` | `ModulePageViewModel` | `N4.AddModulePageViewModel` ✓ |
| `N3.NotificationsPageViewModel` | 自身 | `AddKeyedTransient` | `NotificationsPageViewModel` | `N4.AddNotificationsPageViewModel` ✓ |
| `N3.ProfileViewModel` | 自身 | `AddKeyedTransient` | `ProfileViewModel` | `N4.AddProfileViewModel` ✓ |
| `N3.RouteViewModel` | 自身 | `AddKeyedTransient` | `RouteViewModel` | `N4.AddRouteViewModel` ✓ |
| `N3.SettingsAuthViewModel` | 自身 | `AddKeyedTransient` | `SettingsAuthViewModel` | `N4.AddSettingsAuthViewModel` ✓ |
| `N3.SettingsViewModel` | 自身 | `AddKeyedSingleton` | `SettingsViewModel` | `N4.AddSettingsViewModel` ✓ |
| `N3.ThemesViewModel` | 自身 | `AddKeyedTransient` | `ThemesViewModel` | `N4.AddThemesViewModel` ✓ |
| `N3.UserViewModel` | 自身 | `AddKeyedTransient` | `UserViewModel` | `N4.AddUserViewModel` ✓ |
| `provider => () => {             var page = provider.`<br>`GetRequiredKeyedService<Control>(nameof(LoginPage))`<br>`;             ((IScaffoldDataContext)page).`<br>`SetDataContext(provider);             return page;  `<br>`       }` | `N1.CreateLoginPage` | `AddTransient` | `—` | `N2.RegisterTypes` |

## 页面 / 视图控件（17 条）

| 页面 | 服务 | 键 | 来源 |
| --- | --- | --- | --- |
| `N1.AboutPage` | `N5.Control` | `AboutPage` | `N4.AddAboutPage` ✓ |
| `N1.AuthPage` | `N5.Control` | `AuthPage` | `N4.AddAuthPage` ✓ |
| `N1.BtnAuthDemoPage` | `N5.Control` | `BtnAuthDemoPage` | `N4.AddBtnAuthDemoPage` ✓ |
| `N1.BtnAuthPage` | `N5.Control` | `BtnAuthPage` | `N4.AddBtnAuthPage` ✓ |
| `N1.LanguageSettings` | `N5.Control` | `LanguageSettings` | `N4.AddLanguageSettings` ✓ |
| `N1.LoggerSettingsPage` | `N5.Control` | `LoggerSettingsPage` | `N4.AddLoggerSettingsPage` ✓ |
| `N1.LoginPage` | `N5.Control` | `LoginPage` | `N4.AddLoginPage` ✓ |
| `N1.MainPage` | `N5.Control` | `MainPage` | `N4.AddMainPage` ✓ |
| `N1.MainWindow` | `N5.Window` | `MainWindow` | `N4.AddMainWindow` ✓ |
| `N1.ModulePage` | `N5.Control` | `ModulePage` | `N4.AddModulePage` ✓ |
| `N1.NotificationsPage` | `N5.Control` | `NotificationsPage` | `N4.AddNotificationsPage` ✓ |
| `N1.ProfilePage` | `N5.Control` | `ProfilePage` | `N4.AddProfilePage` ✓ |
| `N1.RoutePage` | `N5.Control` | `RoutePage` | `N4.AddRoutePage` ✓ |
| `N1.SettingsAuthPage` | `N5.Control` | `SettingsAuthPage` | `N4.AddSettingsAuthPage` ✓ |
| `N1.ThemesSettings` | `N5.Control` | `ThemesSettings` | `N4.AddThemesSettings` ✓ |
| `N1.UserPage` | `N5.Control` | `UserPage` | `N4.AddUserPage` ✓ |
| `N1.Welcome` | `N5.Control` | `Welcome` | `N4.AddWelcome` ✓ |

## 导航路由（15 条）

| 目标 | 页面 / 工厂 | ViewModel | 容器 | 页面键 | ViewModel 键 | 来源 |
| --- | --- | --- | --- | --- | --- | --- |
| `About` | `N1.AboutPage` | `—` | `Common` | `AboutPage` | `—` | `N2.OnInitialized` |
| `AuthPage` | `N1.AuthPage` | `—` | `Common` | `AuthPage` | `—` | `N2.OnInitialized` |
| `BtnAuthDemoPage` | `N1.BtnAuthDemoPage` | `—` | `Common` | `BtnAuthDemoPage` | `—` | `N6.CommNavigationRegister` ✓ |
| `BtnAuthPage` | `N1.BtnAuthPage` | `—` | `Common` | `BtnAuthPage` | `—` | `N2.OnInitialized` |
| `LanguageSettings` | `N1.LanguageSettings` | `—` | `Common` | `LanguageSettings` | `—` | `N2.OnInitialized` |
| `LoggerSettingsPage` | `N1.LoggerSettingsPage` | `—` | `Common` | `LoggerSettingsPage` | `—` | `N6.CommNavigationRegister` ✓ |
| `MainPage` | `N1.MainPage` | `—` | `Common` | `MainPage` | `—` | `N2.OnInitialized` |
| `ModulePage` | `N1.ModulePage` | `—` | `Common` | `ModulePage` | `—` | `N6.CommNavigationRegister` ✓ |
| `Notifications` | `N1.NotificationsPage` | `—` | `Common` | `NotificationsPage` | `—` | `N2.OnInitialized` |
| `ProfilePage` | `N1.ProfilePage` | `—` | `Common` | `ProfilePage` | `—` | `N2.OnInitialized` |
| `RoutePage` | `N1.RoutePage` | `—` | `Common` | `RoutePage` | `—` | `N2.OnInitialized` |
| `SettingsAuthPage` | `N1.SettingsAuthPage` | `—` | `Common` | `SettingsAuthPage` | `—` | `N2.OnInitialized` |
| `Themes` | `N1.ThemesSettings` | `—` | `Common` | `ThemesSettings` | `—` | `N2.OnInitialized` |
| `UserPage` | `N1.UserPage` | `—` | `Common` | `UserPage` | `—` | `N2.OnInitialized` |
| `Welcome` | `N1.Welcome` | `—` | `Common` | `Welcome` | `—` | `N2.OnInitialized` |
