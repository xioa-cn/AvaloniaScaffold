using System.ComponentModel;
using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DiProvider.Attributes;
using Scaffold.DiProvider.Gen;
using Scaffold.Modules.Scaffold.Docs.Views;
using Scaffold.Mvvm.Navigation;
using Scaffold.Mvvm.Navigation;

namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

[Service, Description("编写附加属性")]
[PageRouter<Control, DiDocsPage>(Target = "BasicsAttachedPropertyDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(BasicsAttachedPropertyDocsViewModel))]
public partial class BasicsAttachedPropertyDocsViewModel : AvaloniaBasicsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(BasicsAttachedPropertyDocsViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public BasicsAttachedPropertyDocsViewModel() { }

    public override string Title => "附加属性";
    public override string Summary => "Grid.Row 写在子控件上，却由 Grid 定义和读取。附加属性适合这种“由一个类型声明、把值存到另一个控件上”的场景，不必为每个宿主派生新类型。若属性只描述控件自身，例如 PageFooter.PageSize，使用上一章的 StyledProperty 即可。";

    public override IReadOnlyList<DocsSection> Sections { get; } = [
        new("注册属性：谁声明，谁保存值？", "下面是项目 RegionManager.AttachedProperties.cs 中的声明，放在 RegionManager 类内部。两个泛型参数分别表示可承载该属性的类型 Control 和值类型 string?；typeof(RegionManager) 才是声明者。静态字段只有一份，属性值却保存在各自的 host 上。Get 和 Set 都要接收宿主，不能把值写到静态字段里。",
            """
            public static readonly AttachedProperty<string?> RegionNameProperty =
                AvaloniaProperty.RegisterAttached<Control, string?>("RegionName", typeof(RegionManager));

            public static string? GetRegionName(Control host) => host.GetValue(RegionNameProperty);
            public static void SetRegionName(Control host, string? value) => host.SetValue(RegionNameProperty, value);
            """),
        new("AXAML 和 C#：给同一个宿主设置区域名", "AXAML 使用“声明类型.属性名”。下面把区域名设在 ContentControl 上，而不是创建一个 RegionManager 控件。也可把字符串替换为 {Binding RegionName}。虽然注册的宿主类型是 Control，但项目挂载区域的逻辑只接受 ContentControl、ItemsControl 及其派生类型。",
            """
            <ContentControl xmlns:region="using:Scaffold.Mvvm.Region.Services"
                            x:Name="DetailHost" region:RegionManager.RegionName="Details" />
            """, "XML"),
        new("让附加属性产生行为", "注册属性只提供存值和通知，不会自动挂载页面。RegionManager 在静态构造函数中订阅变更。名字改变时，UpdateHost 检查宿主并更新挂载；名字为空时解除挂载。将行为放在变更处理器中，而不是只放在 SetRegionName 里，这样从绑定或样式改变有效值时也会生效。",
            """
            RegionNameProperty.Changed.AddClassHandler<Control>((host, _) => UpdateHost(host));
            """),
        new("读取、清除和继承有什么区别？", "在页面代码中可用下面的静态访问器。RegionName 没有启用继承；同一个声明者的 RegionManagerProperty 则注册了 inherits: true，供后代挂载点沿逻辑树取得局部管理器。若要撤销某个宿主自己的覆盖并恢复继承，应 ClearValue；显式设置本地 null 并不等于移除本地值。",
            """
            RegionManager.SetRegionName(DetailHost, "Details");
            var name = RegionManager.GetRegionName(DetailHost);
            RegionManager.SetRegionName(DetailHost, null);
            DetailHost.ClearValue(RegionManager.RegionManagerProperty);
            """)
    ];
}
