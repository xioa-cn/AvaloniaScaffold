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
[Description("列表模板调用父 VM 命令")]
[PageRouter<Control, DiDocsPage>(Target = "ParentCommandDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsParentCommandViewModel))]
public partial class MvvmDocsParentCommandViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsParentCommandViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsParentCommandViewModel() { }

    public string PageTitle => "MVVM 文档";
    public string Breadcrumb => "开发文档  /  MVVM  /  列表模板命令";
    public string Title => "列表模板调用父 VM 命令";
    public string Summary => "订单列表每行有一个删除按钮。订单对象知道自己的标题，页面 VM 管理整个订单集合。按钮需要两条来源不同的绑定：Command 向上找页面 VM，CommandParameter 留在当前行。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("父 VM 接收要删除的订单", "下面是独立示例。在页面 VM 上声明接受 OrderRow 参数的命令，不必给每条订单保存父 VM 的引用。[RelayCommand] 根据 RemoveOrder 方法生成公开的 RemoveOrderCommand。Orders.Remove(order) 移除传入的实例，ObservableCollection 通知列表更新。",
            """
            using System.Collections.ObjectModel;
            using CommunityToolkit.Mvvm.Input;
            using Scaffold.Mvvm.Mvvm;

            namespace Demo.ViewModels;

            public sealed class OrderRow(string title) {
                public string Title { get; } = title;
            }

            public partial class OrdersViewModel : ViewModelBase {
                public ObservableCollection<OrderRow> Orders { get; } = [new("订单 A"), new("订单 B")];

                [RelayCommand]
                private void RemoveOrder(OrderRow? order) {
                    if (order is not null) Orders.Remove(order);
                }
            }
            """),
        new("行按钮分别绑定命令和参数", "把这段内容放在 DataContext 已由框架设置为 OrdersViewModel 的页面中。ItemsSource 从页面读取 Orders。进入 DataTemplate 后，上下文变成 OrderRow，所以 Title 和不写路径的 {Binding} 都来自当前行。只有 Command 改从祖先 UserControl 的 DataContext 读取；显式转换让编译绑定能找到 OrdersViewModel.RemoveOrderCommand。",
            """
            <UserControl xmlns="https://github.com/avaloniaui"
                         xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                         xmlns:vm="using:Demo.ViewModels"
                         x:DataType="vm:OrdersViewModel" x:CompileBindings="True">
                <ListBox ItemsSource="{Binding Orders}">
                    <ListBox.ItemTemplate>
                        <DataTemplate x:DataType="vm:OrderRow">
                            <StackPanel Orientation="Horizontal" Spacing="8">
                                <TextBlock Text="{Binding Title}" />
                                <Button Content="删除"
                                        Command="{CompiledBinding $parent[UserControl].((vm:OrdersViewModel)DataContext).RemoveOrderCommand}"
                                        CommandParameter="{Binding}" />
                            </StackPanel>
                        </DataTemplate>
                    </ListBox.ItemTemplate>
                </ListBox>
            </UserControl>
            """, "XML"),
        new("为什么不使用 SelectedItem", "先选中订单 A，再点订单 B 行内的删除按钮：命令应收到 B，不依赖点击时控件是否改变选择。行按钮处理的是按钮所在行，用 CommandParameter 传当前对象；列表外的工具栏如果明确要求删除选中项，才读取 SelectedItem 或 VM 的 SelectedOrder。"),
        new("找不到命令或参数不对时", "如果编译器提示 OrderRow 上没有 RemoveOrderCommand，说明 Command 仍在行上查找。如果模板中又嵌套了 UserControl，最近的 UserControl 可能不是页面；检查其实际 DataContext，必要时把 $parent 的类型改成具体页面类型。不要把整行的 DataContext 改成父 VM，否则标题和参数也会改读页面。命令需要 OrderRow 时传 {Binding}，不是 {Binding Title}。"),
        new("对照项目中的标签页按钮", "Common/Scaffold.Foundation.Views/Windows/MainPage.axaml 的标签模板用相同写法：从祖先 UserControl 的 MainPageViewModel 取 NavigateCommand 或 CloseTabCommand，用 CommandParameter 传入当前标签。可以对照这两个按钮检查自己的命令来源和参数来源。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
