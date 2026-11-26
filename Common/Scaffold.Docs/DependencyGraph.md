> 本文件由代码生成器 `DependencyGraphGenerator` 自动生成，请勿手动修改。

# 容器依赖清单：Scaffold.Docs

来源：无标记为手写；✓ 为生成扩展有调用点；○ 为未发现调用点。仅统计本项目，不代表运行时已执行。

## 名称简写

- N1：`Scaffold.Modules.Scaffold.Docs.ViewModels`
- N2：`Microsoft.Extensions.DependencyInjection.`<br>`GeneratedScaffoldDocsServiceCollectionExtensions`
- N3：`Scaffold.Modules.Scaffold.Docs.Views`
- N4：`Avalonia.Controls`

## 容器服务（12 条）

| 实现 / 工厂 | 服务 | 注册方式 | 键 | 来源 |
| --- | --- | --- | --- | --- |
| `N1.DiDocsDiComponentViewModel` | 自身 | `AddKeyedSingleton` | `DiDocsDiComponentViewModel` | `N2.AddDiDocsDiComponentViewModel` ✓ |
| `N1.DiDocsDiIAutomaticGenerationViewModel` | 自身 | `AddKeyedSingleton` | `DiDocsDiIAutomaticGenerationViewModel` | `N2.AddDiDocsDiIAutomaticGenerationViewModel` ✓ |
| `N1.DiDocsDiInjectViewModel` | 自身 | `AddKeyedSingleton` | `DiDocsDiInjectViewModel` | `N2.AddDiDocsDiInjectViewModel` ✓ |
| `N1.DiDocsDiServiceViewModel` | 自身 | `AddKeyedSingleton` | `DiDocsDiServiceViewModel` | `N2.AddDiDocsDiServiceViewModel` ✓ |
| `N1.ScaffoldDocsModuleCreateViewModel` | 自身 | `AddKeyedSingleton` | `ScaffoldDocsModuleCreateViewModel` | `N2.AddScaffoldDocsModuleCreateViewModel` ✓ |
| `N1.ScaffoldDocsModuleNameViewModel` | 自身 | `AddKeyedSingleton` | `ScaffoldDocsModuleNameViewModel` | `N2.AddScaffoldDocsModuleNameViewModel` ✓ |
| `N1.ScaffoldDocsPageRouterViewModel` | 自身 | `AddKeyedSingleton` | `ScaffoldDocsPageRouterViewModel` | `N2.AddScaffoldDocsPageRouterViewModel` ✓ |
| `N1.ScaffoldDocsRouteRegisterViewModel` | 自身 | `AddKeyedSingleton` | `ScaffoldDocsRouteRegisterViewModel` | `N2.AddScaffoldDocsRouteRegisterViewModel` ✓ |
| `N1.ScaffoldDocsRouterGenViewModel` | 自身 | `AddKeyedSingleton` | `ScaffoldDocsRouterGenViewModel` | `N2.AddScaffoldDocsRouterGenViewModel` ✓ |
| `N1.ScaffoldDocsScaffoldModuleViewModel` | 自身 | `AddKeyedSingleton` | `ScaffoldDocsScaffoldModuleViewModel` | `N2.AddScaffoldDocsScaffoldModuleViewModel` ✓ |
| `N1.ScaffoldDocsSingletonModuleViewModel` | 自身 | `AddKeyedSingleton` | `ScaffoldDocsSingletonModuleViewModel` | `N2.AddScaffoldDocsSingletonModuleViewModel` ✓ |
| `N3.DiDocsPage` | `N4.Control` | `AddKeyedTransient` | `DiDocsPage` | `N2.AddDiDocsPage` ✓ |

## 页面 / 视图控件（1 条）

| 页面 | 服务 | 键 | 来源 |
| --- | --- | --- | --- |
| `N3.DiDocsPage` | `N4.Control` | `DiDocsPage` | `N2.AddDiDocsPage` ✓ |

## 导航路由（0 条）

| 目标 | 页面 / 工厂 | 容器 | 键 | 来源 |
| --- | --- | --- | --- | --- |
