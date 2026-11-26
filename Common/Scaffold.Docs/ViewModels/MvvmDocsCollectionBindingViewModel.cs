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
[Description("集合与列表绑定：订单行、选中项与变更通知")]
[PageRouter<Control, DiDocsPage>(Target = "CollectionBindingDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsCollectionBindingViewModel))]
public partial class MvvmDocsCollectionBindingViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsCollectionBindingViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsCollectionBindingViewModel() { }

    public string PageTitle => "MVVM 文档";
    public string Breadcrumb => "开发文档  /  MVVM  /  集合与列表绑定";
    public string Title => "集合与列表绑定：订单行、选中项与变更通知";
    public string Summary => "新增订单改变的是列表成员，订单改名改变的是已有对象，点选订单改变的是当前选择。三者可以独立发生：关键是让发生变化的对象通知正在观察它的绑定。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("列表类型怎么选：先看页面显示后还会不会增删", "订单查询每次返回一整页，显示后不再增删，用 List<OrderRow> 保存结果就够了；如果使用方只需要读取，可以把属性声明为 IReadOnlyList<OrderRow>。List 能作为 ItemsSource，但对同一个 List 调用 Add 或 Remove 不会向界面发出集合变更通知。下一次查询若换成新列表，应由 VM 通知 Orders 属性已变。IReadOnlyList 只限制通过这个接口修改列表，不保证底层数据不可变，也不保证提供变更通知。"),
        new("逐条编辑用 ObservableCollection，批次操作可用 AvaloniaList", "订单编辑页每次新增、删除或移动一行，用 .NET 的 ObservableCollection<OrderRow> 即可：控件能收到集合通知，VM 也不需要依赖 Avalonia 的集合类型。若是滚动加载订单，每次都要把整页结果追加到当前列表，或者拖动连续多行重新排序，AvaloniaList<OrderRow> 提供 AddRange 和 MoveRange，可以直接表达这些操作。选择依据是修改方式，不是订单数量。"),
        new("IAvaloniaList 和 AvaloniaList 不是两种实现", "AvaloniaList<OrderRow> 是实际存放订单的集合；IAvaloniaList<OrderRow> 是它实现的接口。如果 Orders 属性或方法参数只需要约定可通知的增删、移动和范围操作，就声明为 IAvaloniaList<OrderRow>，创建实例时仍用 new AvaloniaList<OrderRow>()。仅仅为了绑定 ItemsSource 或 SelectedItem，不必引入这个接口。无论用哪种集合，行内标题变化都由 OrderRow 通知，选中项变化由页面 VM 通知。"),
        new("用 ItemsSource 显示订单，用 SelectedItem 记录选择", "假设页面的 DataContext 是下面的 OrdersViewModel。ListBox 从页面 VM 读取 Orders；每行的 DataContext 则是一条 OrderRow，所以模板直接绑定 Title。单选时 SelectedItem 是订单对象本身，不是行号或标题。TwoWay 让点击行写回 SelectedOrder，也让 VM 能选中 Orders 中的一个实例。没有选择时 SelectedOrder 为 null。",
            """
            <ListBox xmlns="https://github.com/avaloniaui"
                     xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                     xmlns:vm="using:Demo.ViewModels"
                     x:DataType="vm:OrdersViewModel" x:CompileBindings="True"
                     ItemsSource="{Binding Orders}"
                     SelectedItem="{Binding SelectedOrder, Mode=TwoWay}">
                <ListBox.ItemTemplate>
                    <DataTemplate x:DataType="vm:OrderRow">
                        <TextBlock Text="{Binding Title}" />
                    </DataTemplate>
                </ListBox.ItemTemplate>
            </ListBox>
            """, "XML"),
        new("集合负责增删，行对象负责改名", "Orders 保持同一个集合实例，因此只需要 getter。Add 和 Remove 会通过 INotifyCollectionChanged.CollectionChanged 通知列表增加或删除行。它们不会替行对象发送 Title 的变更通知。OrderRow 继承项目的 ViewModelBase，通过 SetProperty 发出 INotifyPropertyChanged.PropertyChanged，现有行就能更新，不用删除重加。SelectedOrder 则是页面 VM 的属性，由页面 VM 通知。",
            """
            using System.Collections.ObjectModel;
            using Scaffold.Mvvm.Mvvm;

            namespace Demo.ViewModels;

            public sealed class OrderRow(string title) : ViewModelBase {
                private string _title = title;
                public string Title {
                    get => _title;
                    set => SetProperty(ref _title, value);
                }
            }

            public sealed class OrdersViewModel : ViewModelBase {
                public ObservableCollection<OrderRow> Orders { get; } = [new("订单 A")];
                private OrderRow? _selectedOrder;
                public OrderRow? SelectedOrder {
                    get => _selectedOrder;
                    set => SetProperty(ref _selectedOrder, value);
                }
            }
            """),
        new("用同一个 VM 验证四个动作", "在 UI 线程上对页面实际绑定的 vm 依次执行。新增后应多一行；选中后应高亮订单 B；改名后应只改变那行文字，行数和选择不变；最后清空选择并移除这条订单。要验证反向写入，可以手动点击订单 A，在 SelectedOrder 的 setter 上观察传入的实例。",
            """
            var order = new OrderRow("订单 B");
            vm.Orders.Add(order);
            vm.SelectedOrder = order;
            order.Title = "订单 B 已审核";
            vm.SelectedOrder = null;
            vm.Orders.Remove(order);
            """),
        new("IAvaloniaList 和 AvaloniaList：一次追加一页订单", "只需要逐条增删时，用 .NET 的 ObservableCollection<OrderRow> 就够了。需要把一页查询结果追加到现有列表时，可以用 Avalonia.Collections 命名空间下的 IAvaloniaList<OrderRow> 声明属性，用 AvaloniaList<OrderRow> 创建实例。把下面两个成员放进前面的 OrdersViewModel，替换原 Orders 声明；ItemsSource 和 SelectedItem 的 XAML 不用改。",
            """
            public Avalonia.Collections.IAvaloniaList<OrderRow> Orders { get; } =
                new Avalonia.Collections.AvaloniaList<OrderRow>();

            public void AppendPage(System.Collections.Generic.IEnumerable<OrderRow> page) {
                Orders.AddRange(page);
            }
            """),
        new("按位置还是按对象修改列表", "AddRange(items) 追加到末尾，InsertRange(index, items) 插入指定位置。Move(oldIndex, newIndex) 移动一行，MoveRange(oldIndex, count, newIndex) 移动连续多行。删除时，RemoveRange(index, count) 按位置删除，RemoveAll(items) 按传入的对象删除，不是传入筛选条件。这些操作改变的是集合成员或顺序；修改 order.Title 时仍由 OrderRow.SetProperty 通知该行。SelectedOrder 也仍是页面 VM 的属性，不由集合代为通知。"),
        new("整批替换和逐项修改不是一回事", "示例使用只读 Orders，因此重新加载时可 Clear 后逐条 Add，使用 IAvaloniaList 时也可 Clear 后 AddRange。如果改为给 Orders 赋一个新集合，要让 Orders 成为可写属性，并在 setter 用 SetProperty 通知 ItemsSource 重新取值。新旧集合中的订单即使编号相同，也可能是不同实例；需要保留选择时，记住订单编号，再从新集合找到对应行赋给 SelectedOrder。"),
        new("按现象排查", "初次显示正常但新增不显示：检查修改的是页面正在使用的集合，而不是另一个 List 或临时副本。行数正确但改名不刷新：检查更新的是该行的 Title setter，不是后备字段。点击后 VM 仍拿不到选中项：检查 SelectedItem 是否绑定到页面 VM 的可写属性，类型是否与行对象一致。项目内可对照 Common/Scaffold.Foundation.Views/Windows/SettingsAuthPage.axaml：ListBox 的 ItemsSource 绑定 Rows，SelectedItem 双向绑定 Selected。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
