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
[Description("IRegionAnimation 与 RegionFadeAnimation：配置区域导航动画")]
[PageRouter<Control, DiDocsPage>(Target = "RegionAnimationDocs", ContainerName = DocsModuleCfg.Module,
    ServiceKey = nameof(DiDocsPage), ViewModelKey = nameof(MvvmDocsRegionAnimationViewModel))]
public partial class MvvmDocsRegionAnimationViewModel : ViewModelBase, INavigationAware, IDocsArticle {
    [ScaffoldConstructor(ServiceKeyed = nameof(MvvmDocsRegionAnimationViewModel), ServiceLifetime = ServiceLifetime.Singleton)]
    public MvvmDocsRegionAnimationViewModel() { }

    public string PageTitle => "区域导航文档";
    public string Breadcrumb => "开发文档  /  区域宿主动画";
    public string Title => "IRegionAnimation 与 RegionFadeAnimation：为区域宿主配置导航动画";
    public string Summary => "动画配置在显示页面的宿主控件上，不是配在路由、页面 VM 或 DI 容器里。同一个页面在不同区域打开，可以呈现不同效果；宿主不设置动画就不会播放。";

    public IReadOnlyList<DocsSection> Sections { get; } = [
        new("AXAML：给一个区域启用淡化效果", "RegionName 和 RegionAnimation 放在同一个宿主上。下面是一个空的 ContentControl 挂载点；ItemsControl 及其派生控件也支持。挂载时需要已有区域管理器，不要同时绑定宿主的 Content 或 ItemsSource。如果修改已有的 MainContent，请替换它的动画属性内容，不要再创建一个同名区域。",
            """
            <ContentControl xmlns="https://github.com/avaloniaui"
                            xmlns:regions="using:Scaffold.Mvvm.Region.Services"
                            regions:RegionManager.RegionName="MainContent">
                <regions:RegionManager.RegionAnimation>
                    <regions:RegionFadeAnimation />
                </regions:RegionManager.RegionAnimation>
            </ContentControl>
            """, "XML"),
        new("RegionFadeAnimation：改变的是宿主，不是两个页面", "这个内置实现读取每轮开始时的 host.Opacity，在 2080 毫秒内从原值变到原值的 65%，再回到原值。例如原值为 0.8，中点是 0.52，而不是 0.65。它不混合新旧页面，也不把淡化当作导航完成的信号。该类是 sealed，没有公开的时长或强度属性；要改变曲线或时长，应替换实现。"),
        new("C#：读取、替换、关闭与恢复", "RegionManager.RegionAnimationProperty 的类型是 AttachedProperty<IRegionAnimation?>。下面四行分别表示四个操作，可放在各自的设置或按钮处理器中；不要为了预览动画连续执行。host 是已挂载的控件，操作在 UI 线程执行。属性变更会取消旧播放；如果该区域仍在导航且新值非 null，新效果随即开始，否则等下次导航。设为 null 不会卸载区域或取消导航。",
            """
            var original = RegionManager.GetRegionAnimation(host);
            RegionManager.SetRegionAnimation(host, new RegionFadeAnimation());
            RegionManager.SetRegionAnimation(host, null);
            RegionManager.SetRegionAnimation(host, original);
            """),
        new("自定义 IRegionAnimation：只实现一个有限周期", "接口唯一的方法是 Task PlayOnceAsync(Control host, CancellationToken cancellationToken)。host 是区域宿主，不是目标页面。下面把淡化周期缩短为 240 毫秒，保留宿主原有透明度，把取消令牌传给 RunAsync。与内置实现一样，动画只临时作用于属性，不直接改写宿主的 Opacity 本地值。写好类后，用 RegionManager.SetRegionAnimation(host, new QuickFade()) 安装。",
            """
            using System;
            using System.Threading;
            using System.Threading.Tasks;
            using Avalonia;
            using Avalonia.Animation;
            using Avalonia.Controls;
            using Avalonia.Styling;
            using Scaffold.Mvvm.Region;

            public sealed class QuickFade : IRegionAnimation {
                public Task PlayOnceAsync(Control host, CancellationToken cancellationToken) {
                    var start = host.Opacity;
                    var cycle = new Animation {
                        Duration = TimeSpan.FromMilliseconds(240),
                        Children = {
                            new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Visual.OpacityProperty, start) } },
                            new KeyFrame { Cue = new Cue(0.5), Setters = { new Setter(Visual.OpacityProperty, start * 0.85) } },
                            new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Visual.OpacityProperty, start) } }
                        }
                    };
                    return cycle.RunAsync(host, cancellationToken);
                }
            }
            """),
        new("什么时候播放，什么时候停止？", "宿主订阅本区域导航服务的 Navigating，不等待动画就继续导航。单纯 Activate 或手动切换选中项不会触发它。一轮异步播放结束时，若令牌未取消且导航仍进行，宿主才播放下一轮；同步完成的 Task 不会循环。导航完成并不立即取消正在播放的一轮，所以看到淡化仍在收尾并不表示页面还没打开。新一轮导航、替换动画或卸载宿主会取消旧播放。自定义动画若添加了遮罩或订阅，应在 finally 中清理；播放异常会写入 Trace，不会变成导航失败。"),
        new("对照主窗口：为什么看到的是遮罩？", "Common/Scaffold.Foundation.Views/Windows/MainPage.axaml 给 WorkspaceHost 显式配置了 NavigationMask，并在外层启用了 AdornerLayer。NavigationMask.cs 把遮罩附到宿主的装饰层；找不到层就直接返回。它通过 RegionManager.IsNavigating(host) 查询宿主所属区域是否还在导航，并在 finally 中移除遮罩。这个方法查询导航状态，不是查询动画是否还在播放。只想替换此区域的效果时，改 WorkspaceHost 的 RegionAnimation 即可，不必改导航服务。"),
        new("源码对照", "在 Common/Scaffold.Mvvm/Region 下，IRegionAnimation.cs 定义播放契约，Services/RegionFadeAnimation.cs 定义内置关键帧，Services/RegionManager.AttachedProperties.cs 负责读取附加属性、监听导航、重复播放和卸载取消。")
    ];

    public bool IsNavigationTarget(NavigationContext context) => true;
    public void OnNavigatedFrom(NavigationContext context) { }
    public void OnNavigatedTo(NavigationContext context) { }
}
