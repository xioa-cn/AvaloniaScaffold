# AvaloniaScaffold

AvaloniaScaffold 是基于 **Avalonia 12 和 .NET 10** 的模块化桌面应用脚手架，面向 Windows、Linux 和 macOS。仓库提供了可直接运行的登录页和多标签工作台，也保留了这些页面背后的实现：从模块注册、页面导航，到权限检查、数据持久化和桌面托盘。开发自己的业务模块时，可以对照运行效果、内置文档和源码。

![AvaloniaScaffold 主界面](img/main.png)

## 快速开始

安装 **.NET 10 SDK**，在有图形桌面的环境中打开终端，从仓库根目录执行：

```sh
dotnet restore AvaloniaScaffold.slnx
dotnet run --project ScaffoldStartup/ScaffoldStartup.csproj
```

使用 IDE 时，打开 [AvaloniaScaffold.slnx](AvaloniaScaffold.slnx)，选择 `ScaffoldStartup` 作为启动项目。首次启动默认进入登录页，可先注册本地账号，再登录工作台。示例的权限数据使用 SQLite，默认连接字符串为 `Data Source=authorization.db`，不需要单独启动数据库服务。

## 工作台里有什么

| 功能 | 可以体验或复用的内容 |
| --- | --- |
| 导航与多窗口 | 在标签页中打开页面，拖动标签头可将页面移到独立窗口，也可以将页面放回主窗口。 |
| 主题与多语言 | 切换浅色、深色或跟随系统；Ursa 控件使用 Semi 主题资源，MaterialColorUtilities 提供动态配色。应用名称与托盘菜单支持语言切换。 |
| 动态权限 | 注册权限项，区分页面访问权限与按钮操作权限；登录、用户和权限管理可作为业务页面的参考实现。 |
| 数据持久化 | 权限模块示范如何用 SqlSugar 对接 SQLite；内置文档介绍 `AppDbContext`、实体映射、Repository、UnitOfWork 和 CodeFirst 建表。 |
| 日志与桌面集成 | 通过内置日志控制台查看运行信息，使用 NLog 记录日志；托盘菜单可打开主窗口或退出应用。 |
| 开发文档 | 工作台内提供与本项目实现对应的示例，涵盖容器注册、MVVM、主题资源、样式、动画、模板和属性等。 |

![关于页面：技术栈、依赖库与核心功能](img/about.png)

## 二次开发从哪里开始

| 想做什么 | 入口 |
| --- | --- |
| 理解启动顺序 | [Program.cs](ScaffoldStartup/Program.cs) 串起配置加载、模块注册、容器构建、窗口服务、托盘和桌面生命周期。 |
| 修改默认窗口或数据库 | [appSettings.json](ScaffoldStartup/appSettings.json) 中的 `Startup` 指定启动模块、页面、窗口和尺寸；`Authorization.ConnectionString` 指定权限数据库。 |
| 接入业务模块或导航项 | 对照 [module.config](ScaffoldStartup/module.config) 的容器与模块声明、[router.json](ScaffoldStartup/router.json) 的导航分组和目标页，以及 [Scaffold.ConnectionLayer](Common/Scaffold.ConnectionLayer/Scaffold.ConnectionLayer.csproj) 的项目引用。 |
| 编写页面并适配主题 | 从 [Scaffold.Foundation.Views](Common/Scaffold.Foundation.Views) 的已有页面入手；桌面与 MVVM 服务位于 [Scaffold.Mvvm](Common/Scaffold.Mvvm)，共享样式与主题位于 [Scaffold.Resources](Common/Scaffold.Resources)。 |
| 参考权限和数据访问实现 | [Scaffold.Authorization](Common/Scaffold.Authorization) 是实际使用方；[Repository](Common/Scaffold.Common.Utils/Repository) 提供数据上下文和仓储基础设施。 |
| 查找文档示例或生成逻辑 | [Scaffold.Docs](Common/Scaffold.Docs) 包含应用内文档源码；[Gen](Gen) 包含依赖注入、权限和多语言的源生成器。 |

## Native AOT 发布

[启动项目](ScaffoldStartup/ScaffoldStartup.csproj) 已启用 `PublishAot`，并引用 [SqlSugar.rd.xml](ScaffoldStartup/SqlSugar.rd.xml) 声明 SqlSugar 所需的运行时元数据。日常开发使用上面的 `dotnet run` 即可；生成原生发布包时，需要在目标平台安装对应的原生编译工具链，并指定运行时标识（RID）。例如，在配置好 C++ 构建工具的 Windows x64 环境中执行：

```sh
dotnet publish ScaffoldStartup/ScaffoldStartup.csproj -c Release -r win-x64
```

发布产物默认位于 `ScaffoldStartup/bin/Release/net10.0/win-x64/publish/`。面向 Linux x64 或 Apple Silicon 时，在对应平台将 RID 替换为 `linux-x64` 或 `osx-arm64`。新增实体映射或依赖后，建议用发布产物验证登录、查询和写入流程，不要只以调试构建判断 AOT 兼容性。

## 许可证

本项目采用 [MIT License](LICENSE)。
