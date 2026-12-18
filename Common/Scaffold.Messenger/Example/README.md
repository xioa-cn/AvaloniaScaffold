# MessagePipe 示例索引

每个示例都可以独立调用。同步入口为 `Run()`，异步入口为 `RunAsync(cancellationToken)`，取消令牌可省略。返回值与下表中的预期结果一致。

```csharp
using Scaffold.Messenger.Example;

var user = LoginNotificationExample.Run();
var alarm = await DeviceAlarmExample.RunAsync();
```

## 在业务模块中使用

- 启动项目在 `AddSharedService()` 前调用一次 `AddMessenger()`。子模块直接通过构造函数注入所需接口。前两个示例展示完整 Host 流程，其余示例用 [ExampleServices](ExampleServices.cs) 简化容器创建。
- 同一 Host 的普通、缓冲和显式单例消息可跨模块传递。发布者与订阅者应选用同一组接口、消息类型和键。作用域消息还要求双方位于同一个作用域。
- 普通订阅只接收订阅之后的消息。需要立即取得最新值时用缓冲接口。页面或模块退出时释放订阅句柄。
- Native AOT 下，开放泛型服务的消息、键、请求和响应使用引用类型。数值可以封装在 `record` 中。自动扫描已关闭，请在处理请求的模块显式注册业务处理器和特性引用的过滤器。

## 普通发布订阅

| 接口或方法 | 示例 | 调用入口 | 预期结果 |
| --- | --- | --- | --- |
| `IPublisher<T>` / `ISubscriber<T>` | [根容器通知标题栏登录成功](LoginNotificationExample.cs) | `LoginNotificationExample.Run()` | 张三 |
| `IAsyncPublisher<TKey,T>` / `IAsyncSubscriber<TKey,T>` | [按设备编号异步记录报警](DeviceAlarmExample.cs) | `await DeviceAlarmExample.RunAsync()` | [PLC-01] 温度过高 |
| `IAsyncPublisher<T>` / `IAsyncSubscriber<T>` | [等待生产记录写入后再返回](PublishSubscribe/AsyncPublishExample.cs) | `await AsyncPublishExample.RunAsync()` | 工单 A17 已完成 |
| `IPublisher<TKey,T>` / `ISubscriber<TKey,T>` | [看板只显示指定工位的计数](PublishSubscribe/KeyedPublishExample.cs) | `KeyedPublishExample.Run()` | 已完成 8 件 |

## 缓冲消息

| 接口或方法 | 示例 | 调用入口 | 预期结果 |
| --- | --- | --- | --- |
| `IBufferedPublisher<T>` / `IBufferedSubscriber<T>` | [新打开的看板立即显示最新设备状态](PublishSubscribe/BufferedPublishExample.cs) | `BufferedPublishExample.Run()` | 运行中 → 暂停 |
| `IBufferedAsyncPublisher<T>` / `IBufferedAsyncSubscriber<T>` | [异步加载最近一次配方并接收切换通知](PublishSubscribe/BufferedAsyncPublishExample.cs) | `await BufferedAsyncPublishExample.RunAsync()` | 配方 A → 配方 B |

## 单例消息

| 接口或方法 | 示例 | 调用入口 | 预期结果 |
| --- | --- | --- | --- |
| `ISingletonPublisher<T>` / `ISingletonSubscriber<T>` | [跨模块广播班次切换](Singleton/SingletonPublishExample.cs) | `SingletonPublishExample.Run()` | 夜班 |
| `ISingletonAsyncPublisher<T>` / `ISingletonAsyncSubscriber<T>` | [多个作业作用域共用同一份异步日志订阅](Singleton/SingletonAsyncPublishExample.cs) | `await SingletonAsyncPublishExample.RunAsync()` | 作业 A、作业 B |
| `ISingletonPublisher<TKey,T>` / `ISingletonSubscriber<TKey,T>` | [跨模块按产线编号广播停机原因](Singleton/SingletonKeyedPublishExample.cs) | `SingletonKeyedPublishExample.Run()` | 一号线缺料 |
| `ISingletonAsyncPublisher<TKey,T>` / `ISingletonAsyncSubscriber<TKey,T>` | [按相机编号异步记录检测结果](Singleton/SingletonKeyedAsyncPublishExample.cs) | `await SingletonKeyedAsyncPublishExample.RunAsync()` | 相机 2 检测合格 |

## 作用域消息

| 接口或方法 | 示例 | 调用入口 | 预期结果 |
| --- | --- | --- | --- |
| `IScopedPublisher<T>` / `IScopedSubscriber<T>` | [隔离两个编辑窗口的草稿](Scoped/ScopedPublishExample.cs) | `ScopedPublishExample.Run()` | 窗口 A 的草稿 |
| `IScopedAsyncPublisher<T>` / `IScopedAsyncSubscriber<T>` | [在单次导入任务内异步报告进度](Scoped/ScopedAsyncPublishExample.cs) | `await ScopedAsyncPublishExample.RunAsync()` | 10% → 100% |
| `IScopedPublisher<TKey,T>` / `IScopedSubscriber<TKey,T>` | [按批次和工位隔离条码](Scoped/ScopedKeyedPublishExample.cs) | `ScopedKeyedPublishExample.Run()` | 条码 A01 |
| `IScopedAsyncPublisher<TKey,T>` / `IScopedAsyncSubscriber<TKey,T>` | [在一次校准中按轴编号异步记录结果](Scoped/ScopedKeyedAsyncPublishExample.cs) | `await ScopedKeyedAsyncPublishExample.RunAsync()` | X 轴校准完成 |

## 请求响应

| 接口或方法 | 示例 | 调用入口 | 预期结果 |
| --- | --- | --- | --- |
| `IRequestHandler<TRequest,TResponse>` | [按物料编码同步查询名称](Requests/RequestExample.cs) | `RequestExample.Run()` | 不锈钢螺母 |
| `IAsyncRequestHandler<TRequest,TResponse>` | [异步读取工单首行](Requests/AsyncRequestExample.cs) | `await AsyncRequestExample.RunAsync()` | WO-1001 |
| `IRequestAllHandler<TRequest,TResponse>` | [一次请求执行多项开工检查](Requests/RequestAllExample.cs) | `RequestAllExample.Run()` | 物料充足、设备就绪 |
| `IAsyncRequestAllHandler<TRequest,TResponse>` | [异步汇总两个仓库的库存](Requests/AsyncRequestAllExample.cs) | `await AsyncRequestAllExample.RunAsync()` | 合计 15 件 |

## 过滤器

| 接口或方法 | 示例 | 调用入口 | 预期结果 |
| --- | --- | --- | --- |
| `MessageHandlerFilter<T>` | [仅接收超过温度上限的读数](Filters/MessageFilterExample.cs) | `MessageFilterExample.Run()` | 81 ℃ |
| `AsyncMessageHandlerFilter<T>` | [异步处理前剔除空条码并清理空格](Filters/AsyncMessageFilterExample.cs) | `await AsyncMessageFilterExample.RunAsync()` | SN-42 |
| `RequestHandlerFilter<TRequest,TResponse>` | [在同步请求处理前校验数量](Filters/RequestFilterExample.cs) | `RequestFilterExample.Run()` | 数量无效、已接收 3 件 |
| `AsyncRequestHandlerFilter<TRequest,TResponse>` | [给异步查询结果附加工单编号](Filters/AsyncRequestFilterExample.cs) | `await AsyncRequestFilterExample.RunAsync()` | [WO-7] 已完工 |

## 独立事件

| 接口或方法 | 示例 | 调用入口 | 预期结果 |
| --- | --- | --- | --- |
| `EventFactory.CreateEvent<T>()` | [为两个窗口创建互相独立的关闭事件](Events/EventExample.cs) | `EventExample.Run()` | 窗口 A 关闭 |
| `EventFactory.CreateAsyncEvent<T>()` | [在单次导出结束时异步写入文件名](Events/AsyncEventExample.cs) | `await AsyncEventExample.RunAsync()` | 报表.csv |
| `EventFactory.CreateBufferedEvent<T>()` | [给独立连接事件设置初始状态](Events/BufferedEventExample.cs) | `BufferedEventExample.Run()` | 未连接 → 已连接 |
| `EventFactory.CreateBufferedAsyncEvent<T>()` | [异步恢复单个下载任务的进度](Events/BufferedAsyncEventExample.cs) | `await BufferedAsyncEventExample.RunAsync()` | 50% → 100% |

## 诊断

| 接口或方法 | 示例 | 调用入口 | 预期结果 |
| --- | --- | --- | --- |
| `MessagePipeDiagnosticsInfo.SubscribeCount` | [检查子模块退出监听后订阅数是否恢复](Diagnostics/SubscriptionCountExample.cs) | `SubscriptionCountExample.Run()` | 0 → 1 → 0 |
| `MessagePipeOptions` | [在子模块查看根容器的消息配置](Diagnostics/OptionsExample.cs) | `OptionsExample.Run()` | 扫描关闭，普通通道 Singleton，请求 Scoped，异步策略 Parallel |
