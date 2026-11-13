# 构造函数依赖注入生成器

`Scaffold.DiProvider.Attributes` 提供特性，命名空间仍为 `Scaffold.DiProvider.Gen`。
每个包含待注册构造函数的项目需要直接引用生成器：

```xml
<ProjectReference Include="路径/Scaffold.DiProvider.Attributes.csproj" />
<ProjectReference Include="路径/Scaffold.DiProvider.Gen.csproj"
                  OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
```

```csharp
public class ExampleService {
    [ScaffoldConstructor(ServiceLifetime = ServiceLifetime.Singleton)]
    public ExampleService(ILogger<ExampleService> logger) { }
}
```

生成器汇总当前项目内所有标记的构造函数，并额外生成 `ModuleServiceCollectionExtensions.g.cs`。
扩展位于 `Microsoft.Extensions.DependencyInjection` 命名空间，入口为
`Add<标记 SingletonModule 的模块类名>()`，无需书写生成类的完整名称。

例如 `[SingletonModule] public partial class FoundationModule` 对应：

```csharp
using Microsoft.Extensions.DependencyInjection;

servicesCollection.AddFoundationModule();
```

一次调用注册当前项目内全部标记的具体类型，返回原 `IServiceCollection`，支持链式调用。
只注册当前程序集，不自动映射接口。现有 `FoundationModule.RegisterTypes` 已接入。
原有注册合集文件保留，项目级扩展委托给该合集，避免重复生成注册逻辑。
注册范围与类型名无关，ViewModel、控制器、仓储及其他类型均可通过构造函数标记注册。
每个 csproj 最多允许一个类标记 `[SingletonModule]`，重复标记会产生 `SDI003` 编译错误。
未声明模块标记时，回退为 `Add<程序集名称移除标点>Module()`（已有 Module 后缀则不重复添加）。

使用显式 `Func<IServiceProvider, TService>` 工厂，直接 new 标记的构造函数，
不使用反射或让容器重新选择构造函数。参数通过 `GetRequiredService<T>` 解析，
`IServiceProvider` 使用工厂的 provider。可选参数及可空参数也要求依赖已注册，不采用默认值。

支持 `Transient`（默认）、`Scoped`、`Singleton`。
`ServiceKeyed` 非 null 时使用 keyed 注册，空字符串也是合法键。
通过 `(provider, key) => factory(provider)` 适配 keyed API，核心工厂仍为
`Func<IServiceProvider, TService>`。
构造参数默认通过 `GetRequiredService<T>` 解析；标记 `[FromKeyedServices("Key")]` 的参数
改用 `GetRequiredKeyedService<T>(provider, "Key")`。支持常量键、枚举键和 `typeof` 键。
`[FromKeyedServices(null)]` 显式使用 null 键；无参 `[FromKeyedServices]` 使用当前类的
`ScaffoldConstructor.ServiceKeyed`（未指定时为 null）。参数上的键与当前类的注册键分别处理。

不支持的构造函数产生 `SDI001` 编译错误；同一类型标记多个构造函数产生 `SDI002`。
## 模块静态单例

`SingletonModuleAttribute` 同时用于模块入口命名和生成 `SingletonModule.g.cs`：

```csharp
[SingletonModule]
public partial class FoundationModule { }

var module = FoundationModule.Instance;
```

生成 `public static FoundationModule Instance { get; } = new FoundationModule();`，
由 CLR 静态初始化保证只初始化一次，并发访问得到同一个实例。
标记不会被派生类继承，不会自动将派生类识别为另一个模块。

- 模块必须是非抽象、非静态、非泛型、非 file 的普通 `partial class`。
- 嵌套模块的外层类型也必须是非泛型、非 file 的普通部分类。
- 必须存在无参构造函数，可以是 private。未声明构造函数时，生成器补充 private 无参构造函数；显式声明的构造函数保持原样。
- 不允许手写同名 `Instance` 成员。静态单例不从 DI 容器解析构造参数。
- 含 required 成员时，应在无参构造函数初始化，并标记 `[SetsRequiredMembers]`。
- `Instance` 不会自动注册到 DI 容器，也不会修改 `[ScaffoldConstructor]` 的生命周期。

| 错误码 | 原因及修复 |
| --- | --- |
| SDI003 | 同一项目有多个模块；错误列出全部模块名称，保留一个标记或拆分项目。 |
| SDI004 | 模块或外层类型缺少 partial；错误定位到类型声明并提示添加关键字。 |
| SDI005 | 模块无法实例化、缺少无参构造函数、Instance 冲突等；错误包含具体修改建议。 |

## 路由常量生成

在模块重写的 `ScaffoldModule.OnInitialized` 方法上添加 `RouterGenAttribute`：

```csharp
[RouterGen(typeof(INavigationService), "Common")]
public override void OnInitialized(IServiceProvider containerProvider) {
    var navigationService = containerProvider.GetRequiredService<INavigationService>();
    navigationService.Register<Control, MainPage>("MainPage");
}
```

在模块所在命名空间生成 `public static class CommonGenRoute`，包含
`public const string MainPage = "MainPage";`，使用 `CommonGenRoute.MainPage` 引用路由。
类名由 `ModuleRouter + "GenRoute"` 组成，不需要为模块添加 partial。

- 只收集标记方法内、接收者类型可隐式转换为 `RouterProviderType` 的实例 `Register` 调用。
- 支持泛型和非泛型重载、命名参数，以及字符串字面量、const、nameof 等编译期常量。
- 路由取 Register 的第一个形参对应实参；字段名和字符串值保持一致，C# 关键字字段使用 @ 转义。
- 同一路由重复出现只生成一个字段，字段按名称排序；没有注册时生成空静态类。
- 只分析方法中的调用语法，不执行条件分支，不跨方法追踪注册，也不收集运行时动态路由。
- 路由包含路径分隔符等非法标识符字符时报告错误，不会静默改名。
- 必须在使用项目中引用生成器作为 Analyzer，才能执行标记位置检查和生成代码。

| 错误码 | 原因及修复 |
| --- | --- |
| SDI017 | 特性未标记在 ScaffoldModule.OnInitialized 的重写方法上。 |
| SDI018 | ModuleRouter 或 RouterProviderType 无效，或生成类与其他类型重名。 |
| SDI019 | Register 的路由不是常量字符串、不是合法字段名，或与生成类同名。 |

## 自动模块注册

在启动项目的一个类上标记 `Scaffold.DiProvider.Attributes.UsingAutoModuleAttribute`。
启动项目需要按本文开头的方式将生成器作为 Analyzer 引用，不需要将入口类声明为 partial。

```csharp
[UsingAutoModule]
public static class Program { }
```

在继承 `ScaffoldModule` 的模块类上声明配置键：

```csharp
[SingletonModule]
[ModuleName("Common")]
public partial class FoundationModule : ScaffoldModule { /* 模块生命周期实现 */ }
```

`ModuleNameAttribute` 位于 `Scaffold.DiProvider.Attributes` 命名空间，标记的是模块类而不是构造函数。
生成器在编译时收集当前程序集和编译引用程序集（包括编译器可见的传递引用）中的模块，
在入口类所在命名空间生成 `ModuleCollection.g.cs`，提供 `void AddLocatorModules(ProjectModule projectModule)`。
字典键使用 `ModuleNameAttribute.ModuleName`，值直接引用对应类型的 `Instance`；不进行运行时反射扫描。
当前程序集的 `Instance` 由单例生成器同步生成；引用模块必须已经生成可访问的 `Instance` 属性。
未标记 `[UsingAutoModule]` 的项目不生成此文件。自动注册只建立模块表，不创建子容器或执行模块生命周期。

生成的方法只负责填充传入实例的模块表，不依赖 `IServiceProvider` 或 `IServiceCollection`。
将方法组作为 `Action<ProjectModule>` 直接传给 `AddProjectModule`；回调在服务注册阶段立即执行。
启用后删除原来的手写 `ModuleCollection`，并删除构建容器后的 `.BuildLocatorModules()` 调用。

```csharp
services.AddProjectModule(ModuleCollection.AddLocatorModules);
```

构建容器后调用 `BuildUsingModules()`，会按配置设置启用模块。
模块配置中的 `Module Name` 必须与声明的模块名称一致。

| 错误码 | 原因及修复 |
| --- | --- |
| SDI007 | 同一项目存在多个自动模块入口；只保留一个 `[UsingAutoModule]` 类。 |
| SDI008 | 模块缺少有效名称、单例标记、基类或可访问的 Instance；按诊断修正声明或引用。 |
| SDI009 | 多个模块使用同一个配置键；为每个模块指定唯一名称。 |
| SDI010 | 入口命名空间已经有 ModuleCollection；移除手写注册类或重命名该类型。 |
