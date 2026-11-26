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
[Description("NavigationParameters：传参、接收与结果处理")]
[PageRouter<Control, DiDocsPage>(Target = "NavigationParametersDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsNavigationParametersViewModel))]
public partial class MvvmDocsNavigationParametersViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsNavigationParametersViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsNavigationParametersViewModel() { }

    public string PageTitle => "区域导航文档";
    public string Breadcrumb => "开发文档  /  导航参数";
    public string Title => "NavigationParameters：从订单列表传 ID 到详情页";
    public string Summary => "打开订单 1042 时，列表不需要持有详情页的 VM。列表用 NavigationParameters 发送订单 ID，详情 VM 从 NavigationContext 接收，列表最后从 NavigationResult 得知这次导航是否完成。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("列表发送：目标是哪个页面，参数是哪个订单", "假设 OrdersContent 区域已挂载，OrderDetails 详情路由已注册。下面是列表 VM 的命令：按钮通过 CommandParameter 传入所选订单的 int 类型 ID。target 保持不变，不需要为每个订单注册一条路由。tab 放在 URI 中，orderId 作为对象参数传入，保留整数类型。",
            """
            [RelayCommand]
            private async Task OpenOrderAsync(int orderId) {
                var parameters = new NavigationParameters { { "orderId", orderId } };
                NavigationResult result = await _regions.RequestNavigateAsync(
                    "OrdersContent", "OrderDetails?tab=items", parameters);

                Status = result.Result switch {
                    true => $"已打开订单 {orderId}",
                    false when result.Error is { } error => $"打开失败：{error.Message}",
                    false => "导航已取消",
                    _ => "导航结果未确定"
                };
            }
            """),
        new("详情接收：在 OnNavigatedTo 中校验", "在实现 INavigationAware 的详情 VM 中，每次进入都读取本次 context，而不是在构造函数中缓存第一次的 ID。context.Uri 保留原目标，context.NavigationService 是执行此次请求的区域导航服务。context.Parameters 同时含有 tab 和 orderId。下面将合法值写入可绑定属性；不合法则抛错，让发送方收到失败而不是误报已打开。",
            """
            [ObservableProperty] public partial int OrderId { get; set; }
            [ObservableProperty] public partial string SelectedTab { get; set; } = "summary";

            public void OnNavigatedTo(NavigationContext context) {
                var args = context.Parameters;
                if (!args.TryGetValue<int>("orderId", out var id) || id <= 0) {
                    throw new ArgumentException("订单详情需要正整数 orderId。");
                }
                OrderId = id;
                SelectedTab = args.GetValue<string>("tab") ?? "summary";
            }
            """),
        new("URI 参数和对象参数怎样合并？", "也可以只发送 OrderDetails?orderId=1042，详情端的 TryGetValue<int> 能转换数字字符串。框架先读查询串，再追加对象参数，键名区分大小写。同一个业务 ID 只选一种传法：如果 URI 写 1042，对象参数又写 2048，单值读取拿到的是前面的 1042，不会被覆盖。对象参数复制条目，不深拷贝对象；只需识别订单时，传 ID 即可。"),
        new("读取参数：单值、多值和缺失", "GetValue<T> 取第一个同名值，缺失时返回默认值，格式错误可能抛异常。TryGetValue<T> 适合必填输入：缺失或转换失败返回 false；键存在但值为 null 时却可返回 true 和默认值，所以订单例子还要检查 id > 0。Add 追加，索引器赋值替换所有同名条目；读取重复键用 GetValues<T>。",
            """
            var args = new NavigationParameters("?tag=urgent&tag=export");
            args.Add("tag", "review");
            var tags = args.GetValues<string>("tag").ToArray();
            args["tag"] = "done";
            """),
        new("结果处理：导航成功不是订单业务成功", "用订单 1042 尝试时，详情应收到 OrderId = 1042、SelectedTab = items。将 orderId 改为 0，详情校验抛出的异常会进入 result.Error；如果原页面拒绝离开，Result 为 false 而 Error 为空。result.Context 可用于定位原始 URI 和参数。它描述的是这次导航，不是详情页提交或保存订单的返回值。使用回调式 RequestNavigate 时，同样在回调中处理 NavigationResult，不要把方法返回的 bool 当成成功。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
