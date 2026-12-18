using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Mvvm;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("请求处理与返回结果")]
[PageRouter<Control, DiDocsPage>(Target = "PipeDocsRequestHandler", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(PipeDocsRequestHandlerViewModel))]
public partial class PipeDocsRequestHandlerViewModel : ViewModelBase, IDocsArticle, INavigationAware {
    [ScaffoldConstructor(ServiceKeyed = nameof(PipeDocsRequestHandlerViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public PipeDocsRequestHandlerViewModel() { }

    public string PageTitle => "MessagePipe 文档";
    public string Title => "请求处理与返回结果";
    public string Breadcrumb => $"开发文档  /  MessagePipe  /  {Title}";
    public string Summary => "通知只说明发生了什么。查询还要拿回结果。先做一次物料查询，再让多个检查项或仓库分别返回答案。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("使用前先看：谁负责释放？", "请求没有 Subscribe 步骤，调用 Invoke 或 await InvokeAsync 后没有订阅句柄要清理。处理器和 Core 由解析它们的作用域管理。自己 CreateScope 就用 using，自己 CreateAsyncScope 就用 await using。请求处理器内部自己创建的流、令牌源等仍由创建者释放，不能提前释放调用方传入的依赖。"),
        new("什么时候使用请求处理器？", "“物料已经入库”是一条通知，发布者不需要拿回结果。“物料 M001 叫什么”需要一个回答，用 IRequestHandler。要汇总多个仓库的回答，用 IRequestAllHandler。前面的泛型参数 TRequest 是传入的数据，后面的 TResponse 是每个处理器的返回类型。"),
        new("第一步，编写查询和处理器", "在模块中新建 RequestExample.cs，文件顶部引入 MessagePipe 和 Microsoft.Extensions.DependencyInjection，再放入下面的类。FindMaterial 携带编码，MaterialLookup 实现业务逻辑。Register 负责登记实现，Run 创建一次查询用的作用域。这里用固定字符串代替数据库，便于先验证调用过程。",
            """
            /// <summary>按物料编码同步查询名称。</summary>
            public static class RequestExample {
                public sealed record FindMaterial(string Code);

                private sealed class MaterialLookup : IRequestHandlerCore<FindMaterial, string> {
                    public string Invoke(FindMaterial request) => request.Code == "M001" ? "不锈钢螺母" : "未知物料";
                }

                public static void Register(IServiceCollection services) {
                    services.AddScoped<IRequestHandlerCore<FindMaterial, string>, MaterialLookup>();
                }

                /// <summary>预期返回“不锈钢螺母”。</summary>
                public static string Run(IServiceProvider module) {
                    using var scope = module.CreateScope();
                    var handler = scope.ServiceProvider.GetRequiredService<IRequestHandler<FindMaterial, string>>();
                    return handler.Invoke(new("M001"));
                }
            }
            """),
        new("第二步，把处理器注册到当前模块", "将第一行加到模块原有的 RegisterTypes 方法，把第二行放到同一模块的 OnInitialized 方法。断点查看 name，M001 应返回“不锈钢螺母”。把 Run 里的编码换成 M999，结果是“未知物料”。注册发生在构建容器之前，查询发生在构建之后。",
            """
            // RegisterTypes(IServiceCollection servicesCollection)
            RequestExample.Register(servicesCollection);

            // OnInitialized(IServiceProvider containerProvider)
            var name = RequestExample.Run(containerProvider);
            """),
        new("为什么注册 Core，调用时却没有 Core？", "AddMessenger 已注册外层 IRequestHandler<TRequest,TResponse>。它会取得当前作用域的 IRequestHandlerCore<TRequest,TResponse> 并接入过滤器。业务模块只需登记 Core。直接调用 Core 会跳过外层过滤流程。处理器按所在模块的容器解析，模块 A 局部注册的 Core 不会自动出现在模块 B。"),
        new("IAsyncRequestHandler 异步读取工单", "在 RegisterTypes 加入 AsyncRequestExample.Register(servicesCollection)。给异步命令所在的服务注入 IServiceProvider module，在命令里调用 await AsyncRequestExample.RunAsync(module)。InvokeAsync 接收请求及取消令牌，这里读取第一行，预期得到 WO-1001。",
            """
            /// <summary>异步读取工单首行。</summary>
            public static class AsyncRequestExample {
                public sealed record ReadOrder(string Content);

                private sealed class OrderReader : IAsyncRequestHandlerCore<ReadOrder, string> {
                    public async ValueTask<string> InvokeAsync(ReadOrder request, CancellationToken cancellationToken) {
                        // 用内存文本模拟外部文件，示例运行时不访问磁盘。
                        using var reader = new StringReader(request.Content);
                        return await reader.ReadLineAsync(cancellationToken) ?? "空工单";
                    }
                }

                public static void Register(IServiceCollection services) {
                    services.AddScoped<IAsyncRequestHandlerCore<ReadOrder, string>, OrderReader>();
                }

                /// <summary>预期返回“WO-1001”。</summary>
                public static async Task<string> RunAsync(IServiceProvider module, CancellationToken cancellationToken = default) {
                    using var scope = module.CreateScope();
                    var handler = scope.ServiceProvider.GetRequiredService<IAsyncRequestHandler<ReadOrder, string>>();
                    // 取消令牌沿调用链传给实际读取操作。
                    return await handler.InvokeAsync(new("WO-1001\n工件数量 20"), cancellationToken);
                }
            }
            """),
        new("IRequestAllHandler 同步执行多项检查", "用 RequestAllExample.Register 登记两个 Core，调用 RequestAllExample.Run(containerProvider)。每个处理器接收同一个请求，各自返回一个字符串。InvokeAll 将它们放入数组，最后用 string.Join 合并。将 Stock 改为 0，物料检查结果会变成“缺料”。",
            """
            /// <summary>一次请求执行多项开工检查。</summary>
            public static class RequestAllExample {
                public sealed record StartCheck(int Stock, bool Ready);

                private sealed class MaterialCheck : IRequestHandlerCore<StartCheck, string> {
                    public string Invoke(StartCheck request) => request.Stock > 0 ? "物料充足" : "缺料";
                }

                private sealed class MachineCheck : IRequestHandlerCore<StartCheck, string> {
                    public string Invoke(StartCheck request) => request.Ready ? "设备就绪" : "设备未就绪";
                }

                public static void Register(IServiceCollection services) {
                    services.AddScoped<IRequestHandlerCore<StartCheck, string>, MaterialCheck>();
                    services.AddScoped<IRequestHandlerCore<StartCheck, string>, MachineCheck>();
                }

                /// <summary>预期返回“物料充足、设备就绪”。</summary>
                public static string Run(IServiceProvider module) {
                    using var scope = module.CreateScope();
                    var handler = scope.ServiceProvider.GetRequiredService<IRequestAllHandler<StartCheck, string>>();
                    var results = handler.InvokeAll(new(Stock: 12, Ready: true));
                    return string.Join("、", results);
                }
            }
            """),
        new("IAsyncRequestAllHandler 异步汇总库存", "在 RegisterTypes 调用 AsyncRequestAllExample.Register，命令中等待 AsyncRequestAllExample.RunAsync(module)。两个仓库各返回一条 Stock，结果为 6 加 9。库存查询互不依赖时可使用 Parallel。若它们共用不支持并发访问的上下文，改为 Sequential。",
            """
            /// <summary>异步汇总两个仓库的库存。</summary>
            public static class AsyncRequestAllExample {
                public sealed record StockQuery(string Code);
                public sealed record Stock(int Count);

                private sealed class Warehouse(int quantity) : IAsyncRequestHandlerCore<StockQuery, Stock> {
                    public ValueTask<Stock> InvokeAsync(StockQuery request, CancellationToken cancellationToken) {
                        cancellationToken.ThrowIfCancellationRequested();
                        return ValueTask.FromResult(new Stock(request.Code == "M001" ? quantity : 0));
                    }
                }

                public static void Register(IServiceCollection services) {
                    services.AddScoped<IAsyncRequestHandlerCore<StockQuery, Stock>>(_ => new Warehouse(6));
                    services.AddScoped<IAsyncRequestHandlerCore<StockQuery, Stock>>(_ => new Warehouse(9));
                }

                /// <summary>预期返回“合计 15 件”。</summary>
                public static async Task<string> RunAsync(IServiceProvider module, CancellationToken cancellationToken = default) {
                    using var scope = module.CreateScope();
                    var handler = scope.ServiceProvider.GetRequiredService<IAsyncRequestAllHandler<StockQuery, Stock>>();
                    // 两个查询互相独立，可以并行等待。共享非线程安全资源时可改用 Sequential。
                    var results = await handler.InvokeAllAsync(new("M001"), AsyncPublishStrategy.Parallel, cancellationToken);
                    return $"合计 {results.Sum(stock => stock.Count)} 件";
                }
            }
            """),
        new("查询时提示无法创建处理器怎么办？", "从异常中的接口开始核对。同步 Core 和异步 Core 的注册不同，两个泛型参数也必须逐个一致。确认 Register 确实在当前模块执行过，并在同一模块创建作用域。只有一个业务答案时只登记一个对应 Core，需要全部结果时显式使用 All 接口。"),
        new("请求发送原理：谁把查询交给 MaterialLookup？", """
            1. RegisterTypes 将 IRequestHandlerCore<FindMaterial, string> 指向 MaterialLookup。
            2. 创建作用域后，解析 IRequestHandler<FindMaterial, string>，容器根据 AddMessenger 的开放泛型注册构造 RequestHandler<FindMaterial, string>。
            3. 外层处理器拿到本作用域的 Core，通过 FilterAttachedRequestHandlerFactory 组合请求过滤器。
            4. Invoke 把请求交给过滤器和 Core，返回的字符串沿相同调用链交回调用方。

            这里没有广播，也不用等待某个页面先订阅。
            """),
        new("在常驻 ViewModel 中怎样真正发一次查询？", "上面已经调用 RequestExample.Register 的前提下，将下面的 MaterialSearch 注册到同一模块。按钮命令注入 MaterialSearch search 并调用 search.Find(\"M001\")。每次调用创建新作用域，所以长期存活的页面不会保留上一次查询的处理器。返回的是独立字符串，可以在作用域释放后继续显示。",
            """
            public sealed class MaterialSearch(IServiceScopeFactory scopes) {
                public string Find(string input) {
                    var code = input.Trim();
                    if (code.Length == 0) return "请输入物料编码";

                    using var scope = scopes.CreateScope();
                    var handler = scope.ServiceProvider
                        .GetRequiredService<IRequestHandler<RequestExample.FindMaterial, string>>();
                    var request = new RequestExample.FindMaterial(code);
                    return handler.Invoke(request);
                }
            }
            """),
        new("多个实现到底会调用哪一个？", "在当前 Microsoft DI 容器中先登记 A 再登记 B，解析单个 Core 时选择最后登记的 B。单处理器接口只得到 B 的结果。All 接口取得该请求类型对应的全部 Core，InvokeAll 能得到 A 和 B。若请求必须有唯一业务答案，请在启动时检查重复注册。若多个实现都要执行，请选用 All 接口。"),
        new("复现实验：处理器漏注册为什么有时不报错？", "用一个尚未登记 Core 的新请求执行下方代码。GetRequiredService<IRequestHandler<...>>() 在构造外层服务时找不到 Core，会抛 InvalidOperationException。All 接口可以解析到空集合，InvokeAll 返回长度 0。若业务要求至少一家仓库回答，空集合不能当作库存为 0。",
            """
            public sealed record MissingStockQuery(string Code);

            public static class EmptyHandlerCheck {
                public static string Run(IServiceProvider module) {
                    using var scope = module.CreateScope();
                    var all = scope.ServiceProvider
                        .GetRequiredService<IRequestAllHandler<MissingStockQuery, string>>();
                    var replies = all.InvokeAll(new("M001"));
                    return replies.Length == 0 ? "没有登记仓库处理器" : string.Join("、", replies);
                }
            }
            """),
        new("延迟枚举时，作用域要活到什么时候？", "InvokeAll 一次取得数组。InvokeAllLazy 返回可枚举结果，真正处理数据的时间可能推迟到遍历时。在 using 块里返回延迟序列，调用方稍后枚举就可能用到已释放的依赖。需要把结果交给外部时，在作用域内完成 ToArray。异步枚举也要在作用域内完成 await foreach。",
            """
            using var scope = module.CreateScope();
            var handler = scope.ServiceProvider
                .GetRequiredService<IRequestAllHandler<RequestAllExample.StartCheck, string>>();
            var check = new RequestAllExample.StartCheck(12, true);
            var results = handler.InvokeAllLazy(check).ToArray(); // 在 scope 有效时走完枚举
            return results;
            """),
        new("异常和重试：一次请求失败是否说明毫无变更？", "处理器可能已经完成部分写入，后面的过滤器或其他处理器才抛异常。并行查询中的另一个操作也可能仍在执行。不要仅凭异常对所有处理器盲目重试。对写入类请求，给每次业务操作分配稳定的业务编号，在持久层检查重复；涉及多个必要步骤时，由业务层明确事务边界和失败后的处理方式。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
