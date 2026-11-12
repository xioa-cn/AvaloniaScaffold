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
`Func<IServiceProvider, TService>`；构造函数依赖仍按无键服务解析。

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
