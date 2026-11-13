# Navigation / Region 服务

实现分别位于 `Navigation/Services` 与 `Region/Services`。参数、结果、上下文保留原命名空间，
使用 partial 将实现放在 Services 中。`INavigationAware`、`IConfirmNavigationRequest` 和
`IRegionMemberLifetime` 是视图/VM 实现的生命周期协议，提供可选基类 `NavigationAware`；
自定义行为继承 `RegionBehavior`，持有事件订阅的行为应实现 `IDisposable` 解除订阅。

## 注册与容器

`MvvmModule` 静态构造函数向 `SharedServiceCollection.Instance` 登记 `NavigationRegistry`、
`INavigationService`、`RegionManager` 和 `IRegionManager`。`INavigationService` 与 `NavigationRegistry`
解析为同一个共享实例，可通过接口注入并注册页面。`AddProjectModule(ModuleCollection.AddLocatorModules)`
访问模块单例时触发静态构造，随后通过 `AddSharedService()` 将共享注册加入父容器。
不要在模块 `RegisterTypes` 中调用 `AddScaffoldRegions()` 重复注册这些共享服务。
该辅助方法仅供测试或有意创建独立、非共享管理器的场景使用。

```csharp
services.AddTransient<SettingsView>(provider => new SettingsView());
```

父容器构建完成后，使用 `SharedServiceCollection.Instance.AddToChild(childServices, parentProvider)`
将父容器创建的共享实例加入子容器，再构建子容器。子容器不会重新创建共享实例。
在模块的 `OnInitialized` 或 UI 初始化流程中，从已导入共享服务的 `containerProvider` 解析：

```csharp
var routes = containerProvider.GetRequiredService<INavigationService>();
routes.Register("settings", typeof(SettingsView), containerName: "CommonContainer");
var manager = containerProvider.GetRequiredService<RegionManager>();
var region = manager.CreateRegion("MainContent");
manager.RequestNavigate("MainContent", "settings?tab=general", result => {
    if (result.Error is not null) {
        // 显示或记录错误。
    }
});
```

命名模块容器与 keyed 服务是不同的概念：

```csharp
routes.Register("settings", typeof(SettingsView), containerName: "CommonContainer", serviceKey: "Settings");
```

页面以父类或接口注册到 DI 时，通过 `serviceType` 指定实际注册类型，`viewType` 仍填写具体页面类型：

```csharp
routes.Register("main", typeof(MainWindow), serviceKey: nameof(MainWindow), serviceType: typeof(Window));
```

也可以使用泛型重载，在编译时约束页面与服务类型的关系：

```csharp
routes.Register<Window, MainWindow>("main", serviceKey: nameof(MainWindow));
```

两个写法等价，选择其一即可。泛型重载同样支持 `containerName`，且只登记导航路由，不添加 DI 服务。

这对应 `[ScaffoldConstructor(ServiceType = typeof(Window), ServiceKeyed = nameof(MainWindow))]`。
若页面在子容器中，仍需填写对应的 `containerName`。普通页面无需传 `serviceType`，原有调用保持不变；
无 Key 的父类或接口注册同样支持。导航按服务类型与 Key 精确解析，不扫描或尝试其他父类，
并校验返回实例符合具体页面类型，避免父类下的其他页面被错误使用。页面复用仍使用具体页面类型。

管理器和导航服务不接收、保存 `IServiceProvider`。每次创建页面时调用
`ScaffoldDiCollection.ServiceProvider(containerName)` 获取现有容器；参数为 null 时按该方法的规则获取父容器。
指定容器不存在时直接报错，不偷偷回退到其他容器。
导航到模块私有视图时必须显式指定其 `containerName`。不改变现有容器父子关系，不创建或释放 DI 容器。
工厂返回的视图实现 `IScaffoldDataContext` 时，使用同一个解析容器调用 `SetDataContext`。
导航生命周期、导航目标判断及 KeepAlive 均通过 `IScaffoldDataContext.GetDataContext()` 读取实际上下文，
不直接读取 Avalonia 控件属性。`ScaffoldViewGenerator` 自动生成两个接口方法；指定 `PropertyName`
时读取的是映射后的属性值，而不是原始 ViewModel。手写接口实现也必须提供读取方法。
类型必须已注册到容器，也可显式提供 `Func<IServiceProvider, object>` 工厂。

## 页面挂载点

```xml
<ContentControl xmlns:regions="using:Scaffold.Mvvm.Region.Services"
                regions:RegionManager.RegionName="MainContent" />
```

宿主进入逻辑树后自动创建区域，不要再手动 `CreateRegion("MainContent")`。
默认管理器从现有父容器解析共享实例；可在祖先控件设置 `RegionManager.RegionManager`，
让后代宿主使用 `CreateRegionManager()` 创建的独立区域作用域，不创建额外 DI 容器。
支持 ContentControl、ItemsControl、ListBox 和 TabControl 等派生控件。
ContentControl 显示活动页面；ItemsControl 显示所有页面；可选择宿主同步活动页与选中项。
用户直接选择列表项只切换区域活动状态，不触发导航确认、导航通知或历史记录。
宿主不能预设 Content、ItemsSource、Items 或对应绑定；离开逻辑树时解除订阅并移除自身区域，
重新进入时创建新区域并重新加载注册页面，不保留旧区域历史，不释放容器拥有的页面实例。

页面发现注册与导航路由注册都需要指定页面所在模块的 **ContainerName**：

```csharp
manager.RegisterViewWithRegion("MainContent", typeof(SettingsView), "CommonContainer");
manager.RegisterViewWithRegion("Sidebar", provider => provider.GetRequiredService<MenuView>(), "CommonContainer");
routes.Register("settings", typeof(SettingsView), containerName: "CommonContainer");
```

这里是 `BuildChildServiceProvider` 使用的容器名称（模块配置中的 `ContainerName`），
只有它与 `ModuleName` 相同时才能直接传模块名称。区域名称、导航路由名称和容器名称互不替代。
页面和生成的 ViewModel 都从同一个指定子容器解析；不存在的容器直接报错，不回退到父容器。
注册可早于区域或子容器创建，但实际挂载或导航时，目标子容器必须已经构建。

## 行为约定

- `Region` 是单活动视图区域；`Views`、`ActiveViews` 是支持集合变更通知的只读集合。
- 区域本身不是 Avalonia 控件；使用附加属性将宿主与区域关联，无需反射扫描 XAML。
- 区域集合、行为集合、导航和历史变更必须在 UI 线程执行。确认回调可从后台线程返回，服务会投递回 UI 线程。
- 先发出 Navigating，再依次确认活动视图和其 DataContext，解析/复用目标，执行 OnNavigatedFrom、激活、OnNavigatedTo 和 Navigated，最后记录历史并返回结果。
- 同一区域等待确认期间，其他导航请求返回失败，不并发修改区域。确认回调重复提交被忽略。
- 成功结果为 `Result=true`，取消和异常均为 `false`，异常另有非空 `Error`；失败通过 NavigationFailed 通知。结果构造函数也接受可空状态。
- 激活/进入回调失败会尽力恢复原活动视图；用户生命周期代码已产生的外部副作用无法自动回滚。
- 默认保留非活动视图；视图或其 DataContext 的 `IRegionMemberLifetime.KeepAlive=false` 时移出区域，但不释放容器拥有的实例。
- 同一注册目标会复用接受 IsNavigationTarget 的实例；拒绝复用的视图通常需要在 DI 注册为 Transient。
- 日志复制参数字典但不深克隆参数对象；成功后记录，取消和失败不改变历史，返回后进行新导航会清除前进记录。
- 参数按添加顺序保存，查询参数在前，显式参数追加在后，同名参数不覆盖。`GetValue<T>` 返回第一个值，`GetValues<T>` 返回全部值。
- 支持查询字符串构造、百分号转义往返、强类型读取与 TryGetValue；字面加号保持加号。基础类型使用固定区域性转换，枚举支持名称转换，不使用 TypeDescriptor 或动态代码。
- 保留可写索引器作为兼容扩展：赋值替换全部同名条目；参数集合不再实现仅允许唯一键的 IReadOnlyDictionary。
- 自定义类型参数直接传对象，不自动使用反射转换器；未找到的 GetValue 返回默认值。上下文仍要求非空服务和 URI，而非完全复制 Prism 的空上下文行为。
- 导航目标必须显式注册，名称区分大小写；不会使用 Type.GetType、程序集扫描、Activator 或表达式编译。

## AOT

内置服务使用显式 DI 工厂注册，导航通过已注册服务或显式工厂创建视图。
调用方提供的工厂及其依赖也应满足 AOT 要求。动态解析仅用于服务查询，不反射调用构造函数。
