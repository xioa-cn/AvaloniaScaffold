using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("消息过滤器与请求过滤器")]
[PageRouter<Control, DiDocsPage>(Target = "PipeDocsHandlerFilter", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(PipeDocsHandlerFilterViewModel))]
public partial class PipeDocsHandlerFilterViewModel : ViewModelBase, IDocsArticle, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(PipeDocsHandlerFilterViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public PipeDocsHandlerFilterViewModel() { }

    public string PageTitle => "MessagePipe 文档";
    public string Title => "消息过滤器与请求过滤器";
    public string Breadcrumb => $"开发文档  /  MessagePipe  /  {Title}";
    public string Summary => "用温度、条码、收货数量和工单编号练习四种过滤器。重点观察 next 收到的参数、调用次数以及最终返回值。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("使用前先看：谁负责释放？", "发布者仍由容器管理。把过滤器传给 Subscribe 后，清理入口仍然是 Subscribe 返回的句柄。手动 new 的过滤器若拥有文件、计时器等资源，需要自己释放。通过 DI 创建的过滤器由对应容器管理。请求过滤器不用退订，自己创建的请求作用域仍要按时释放。"),
        new("过滤器在哪一步生效？", "以温度报警为例。传感器每次上报都发布消息，记录器保存全部读数，报警器只关心超过 80 ℃ 的读数。把过滤器交给报警器的订阅即可。next 表示后续处理，调用一次让消息继续，不调用则到此结束。一般不要对同一条消息重复调用 next。"),
        new("MessageHandlerFilter 同步筛选温度", "文件顶部引入 MessagePipe 和 Microsoft.Extensions.DependencyInjection。把下面的类放在模块中，在 OnInitialized 里调用 MessageFilterExample.Run(containerProvider)。81 超过上限，60 被过滤。把判断改为大于等于，再试一条正好 80 的读数。",
            """
            /// <summary>仅接收超过温度上限的读数。</summary>
            public static class MessageFilterExample {
                public sealed record Temperature(int Degrees);

                private sealed class OverLimit(int limit) : MessageHandlerFilter<Temperature> {
                    public override void Handle(Temperature message, Action<Temperature> next) {
                        // 调用 next 才会继续执行后面的过滤器和订阅回调。
                        if (message.Degrees > limit) next(message);
                    }
                }

                /// <summary>预期返回“81 ℃”。</summary>
                public static string Run(IServiceProvider module) {
                    var publisher = module.GetRequiredService<IPublisher<Temperature>>();
                    var subscriber = module.GetRequiredService<ISubscriber<Temperature>>();
                    var alarms = new List<string>();
                    // 直接把过滤器实例传给当前订阅，其他订阅者仍可收到全部读数。
                    using var subscription = subscriber.Subscribe(t => alarms.Add($"{t.Degrees} ℃"), new OverLimit(80));
                    publisher.Publish(new(81));
                    publisher.Publish(new(60));
                    return string.Join("、", alarms);
                }
            }
            """),
        new("AsyncMessageHandlerFilter 清理条码", "在注入 IServiceProvider module 的异步命令里调用 await AsyncMessageFilterExample.RunAsync(module)。空白输入直接结束，有效输入去掉首尾空格。返回 next 的 ValueTask，才能让发布者等待后续回调完成。",
            """
            /// <summary>异步处理前剔除空条码并清理空格。</summary>
            public static class AsyncMessageFilterExample {
                private sealed class CleanBarcode : AsyncMessageHandlerFilter<string> {
                    public override ValueTask HandleAsync(string message, CancellationToken token,
                        Func<string, CancellationToken, ValueTask> next) {
                        token.ThrowIfCancellationRequested();
                        // 跳过空白输入，其余消息清理后继续传递，并保留原调用的取消令牌。
                        return string.IsNullOrWhiteSpace(message) ? ValueTask.CompletedTask : next(message.Trim(), token);
                    }
                }

                /// <summary>预期返回“SN-42”。</summary>
                public static async Task<string> RunAsync(IServiceProvider module, CancellationToken cancellationToken = default) {
                    var publisher = module.GetRequiredService<IAsyncPublisher<string>>();
                    var subscriber = module.GetRequiredService<IAsyncSubscriber<string>>();
                    using var output = new StringWriter();
                    using var subscription = subscriber.Subscribe(async (code, token) => {
                        await output.WriteAsync(code.AsMemory(), token);
                    }, new CleanBarcode());
                    await publisher.PublishAsync("   ", cancellationToken);
                    await publisher.PublishAsync(" SN-42 ", cancellationToken);
                    return output.ToString();
                }
            }
            """),
        new("RequestHandlerFilter 校验请求参数", "请求必须给出回答。数量无效时直接返回提示，数量有效时返回 next 的业务结果。先在 RegisterTypes 中调用 RequestFilterExample.Register(servicesCollection)，再在 OnInitialized 中调用 RequestFilterExample.Run(containerProvider)。注意处理器类上的特性和注册方法中的 AddTransient 缺一不可。",
            """
            /// <summary>在同步请求处理前校验数量。</summary>
            public static class RequestFilterExample {
                public sealed record Receive(int Quantity);

                private sealed class CheckQuantity : RequestHandlerFilter<Receive, string> {
                    public override string Invoke(Receive request, Func<Receive, string> next) =>
                        request.Quantity <= 0 ? "数量无效" : next(request);
                }

                [RequestHandlerFilter(typeof(CheckQuantity))]
                private sealed class Receiver : IRequestHandlerCore<Receive, string> {
                    public string Invoke(Receive request) => $"已接收 {request.Quantity} 件";
                }

                public static void Register(IServiceCollection services) {
                    services.AddTransient<CheckQuantity>();
                    services.AddScoped<IRequestHandlerCore<Receive, string>, Receiver>();
                }

                /// <summary>预期返回“数量无效、已接收 3 件”。</summary>
                public static string Run(IServiceProvider module) {
                    using var scope = module.CreateScope();
                    var handler = scope.ServiceProvider.GetRequiredService<IRequestHandler<Receive, string>>();
                    return $"{handler.Invoke(new(0))}、{handler.Invoke(new(3))}";
                }
            }
            """),
        new("AsyncRequestHandlerFilter 加工查询结果", "调用 AsyncRequestFilterExample.Register 登记过滤器和 Core。在异步命令里等待 AsyncRequestFilterExample.RunAsync(module)。先 await next 得到“已完工”，再拼上工单号。若只看到状态而没有编号，检查是否绕过外层 IAsyncRequestHandler 直接调用了 Core。",
            """
            /// <summary>给异步查询结果附加工单编号。</summary>
            public static class AsyncRequestFilterExample {
                public sealed record Query(string OrderNumber);

                private sealed class IncludeOrderNumber : AsyncRequestHandlerFilter<Query, string> {
                    public override async ValueTask<string> InvokeAsync(Query request, CancellationToken token,
                        Func<Query, CancellationToken, ValueTask<string>> next) {
                        var status = await next(request, token);
                        return $"[{request.OrderNumber}] {status}";
                    }
                }

                [AsyncRequestHandlerFilter(typeof(IncludeOrderNumber))]
                private sealed class StatusReader : IAsyncRequestHandlerCore<Query, string> {
                    public ValueTask<string> InvokeAsync(Query request, CancellationToken cancellationToken) {
                        cancellationToken.ThrowIfCancellationRequested();
                        return ValueTask.FromResult(request.OrderNumber == "WO-7" ? "已完工" : "未找到");
                    }
                }

                public static void Register(IServiceCollection services) {
                    services.AddTransient<IncludeOrderNumber>();
                    services.AddScoped<IAsyncRequestHandlerCore<Query, string>, StatusReader>();
                }

                /// <summary>预期返回“[WO-7] 已完工”。</summary>
                public static async Task<string> RunAsync(IServiceProvider module, CancellationToken cancellationToken = default) {
                    using var scope = module.CreateScope();
                    // 解析外层处理器才能经过过滤器，直接调用 Core 会绕过过滤步骤。
                    var handler = scope.ServiceProvider.GetRequiredService<IAsyncRequestHandler<Query, string>>();
                    return await handler.InvokeAsync(new("WO-7"), cancellationToken);
                }
            }
            """),
        new("为什么有的示例没有 AddTransient？", "前两个示例在 Subscribe 时直接传入过滤器实例，该订阅已经知道用哪个对象。后两个示例在处理器上声明过滤器类型，需要由模块容器创建实例。脚手架关闭了自动扫描，使用特性时仍要登记具体过滤器类型。"),
        new("处理原理：next 代表哪一步？", "订阅建立时，MessagePipe 会把过滤器和最终的消息处理函数组合起来。每次发送先进入外层过滤器，调用 next 才进入下一层，最里面是 Subscribe 的业务回调。next 返回后仍可以记录耗时或加工结果。请求也采用类似过程，但每一层都必须给上层返回 TResponse。"),
        new("动手验证：两个过滤器谁先进入，谁先结束？", "把下面的类放在同一个模块。调用 FilterOrderCheck.Run(containerProvider)。虽然先传入 A，但 B 的 Order 更小，所以进入顺序是 B、A，随后执行接收函数，退出顺序是 A、B。这里用 finally 保证后续代码抛错时仍记录退出。不要靠相同 Order 下的碰巧顺序表达业务依赖。",
            """
            public static class FilterOrderCheck {
                public sealed record Sample(string Text);

                private sealed class Trace(string name, List<string> log) : MessageHandlerFilter<Sample> {
                    public override void Handle(Sample message, Action<Sample> next) {
                        log.Add("进入" + name);
                        try {
                            next(message);
                        } finally {
                            log.Add("退出" + name);
                        }
                    }
                }

                public static string Run(IServiceProvider module) {
                    var log = new List<string>();
                    var receiver = module.GetRequiredService<ISubscriber<Sample>>();
                    using var listener = receiver.Subscribe(
                        m => log.Add(m.Text),
                        new Trace("A", log) { Order = 5 },
                        new Trace("B", log) { Order = 1 });
                    module.GetRequiredService<IPublisher<Sample>>().Publish(new("接收"));
                    return string.Join(" → ", log);
                }
            }
            """),
        new("容易写错的三处 next", "没有调用 next，订阅回调不会执行。对同一条消息调用两次 next，后面的回调也会执行两次。异步过滤器中直接丢弃 next 返回的 ValueTask，发送方可能提前结束并错过异常。无需做后处理时直接 return next(message, token)，需要记录耗时或改结果时先 await，再继续。"),
        new("为什么给一个订阅加了过滤器，别人仍然收到原数据？", "Subscribe(handler, filter) 的 filter 只作用于这一次订阅。若同一条码要供其他模块使用，接收方清理空格不会自动改变其他订阅者看到的字符串。全系统必须一致的规范化可以在发布前执行。不要原地修改多个订阅者共享的可变对象，建议构造新消息再交给 next。"),
        new("易错点：特性写好了，运行时却找不到过滤器", "检查特性中 typeof 指向的具体类型是否在处理器所在模块有注册。只给接口注册实现，未必能按具体类型解析。再检查业务是否直接调用了 Core。Common/Scaffold.Messenger/PipeScaffoldExtensions.cs 为模块各自创建过滤器工厂，登记到父容器的普通业务服务不一定能在子容器中解析。"),
        new("同一个过滤器被多条消息同时调用怎么办？", "如果过滤器把当前条码、请求时间等存在实例字段，下一条消息可能覆盖上一条尚未用完的数据。把本次调用的临时数据放到方法局部变量中。统计总数时使用 Interlocked 或其他适合并发的结构。回调需要访问数据库时，不要把一次请求的上下文长期保存在单例过滤器中。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
