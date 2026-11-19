using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Microsoft.Extensions.DependencyInjection;
using Scaffold.DependencyInjection.Extensions;

namespace Scaffold.Mvvm.Region.Services;

public sealed partial class RegionManager {
    private static readonly ConditionalWeakTable<Control, RegionHost> Hosts = new();

    public static readonly AttachedProperty<IRegionAnimation?> RegionAnimationProperty =
        AvaloniaProperty.RegisterAttached<Control, IRegionAnimation?>("RegionAnimation", typeof(RegionManager));

    public static IRegionAnimation? GetRegionAnimation(Control host) => host.GetValue(RegionAnimationProperty);
    public static bool IsNavigating(Control host) => Hosts.TryGetValue(host, out var state) && state.IsNavigating;
    public static void SetRegionAnimation(Control host, IRegionAnimation? value) => host.SetValue(RegionAnimationProperty, value);

    /// <summary>区域挂载点名称；支持 ContentControl、ItemsControl 及其派生控件。</summary>
    public static readonly AttachedProperty<string?> RegionNameProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("RegionName", typeof(RegionManager));

    /// <summary>可继承的区域管理器；未指定时使用现有父容器中的共享管理器。</summary>
    public static readonly AttachedProperty<IRegionManager?> RegionManagerProperty =
        AvaloniaProperty.RegisterAttached<Control, IRegionManager?>("RegionManager", typeof(RegionManager), inherits: true);

    /// <summary>注册附加属性变更处理器，不创建服务容器。</summary>
    static RegionManager() {
        RegionAnimationProperty.Changed.AddClassHandler<Control>((host, _) => {
            if (Hosts.TryGetValue(host, out var state)) state.ResetAnimation();
        });
        RegionNameProperty.Changed.AddClassHandler<Control>((host, _) => UpdateHost(host));
        RegionManagerProperty.Changed.AddClassHandler<Control>((host, _) => UpdateHost(host));
    }

    /// <summary>读取挂载点名称。</summary>
    /// <param name="host">设置了 RegionName 的宿主控件。</param>
    /// <returns>区域名称；未设置时返回 null。</returns>
    public static string? GetRegionName(Control host) => host.GetValue(RegionNameProperty);

    /// <summary>设置挂载点名称；设为 null 或空字符串时解除挂载。</summary>
    /// <param name="host">用于显示页面的 ContentControl、ItemsControl 或其派生控件。</param>
    /// <param name="value">管理器内唯一的区域名称，不是模块容器名；null、空或空白字符串解除挂载。</param>
    public static void SetRegionName(Control host, string? value) => host.SetValue(RegionNameProperty, value);

    /// <summary>读取显式指定或从逻辑树祖先继承的管理器。</summary>
    /// <param name="host">要读取区域作用域的控件。</param>
    /// <returns>附加属性中的有效管理器；未设置时返回 null，此方法本身不解析默认共享管理器。</returns>
    public static IRegionManager? GetRegionManager(Control host) => host.GetValue(RegionManagerProperty);

    /// <summary>设置局部管理器，使后代挂载点使用同一区域作用域。</summary>
    /// <param name="host">区域宿主或其逻辑树祖先控件。</param>
    /// <param name="value">局部区域管理器；null 表示挂载时使用父容器的默认共享管理器。恢复祖先继承应清除该附加属性的本地值。</param>
    public static void SetRegionManager(Control host, IRegionManager? value) => host.SetValue(RegionManagerProperty, value);

    /// <summary>更新挂载配置；在进入逻辑树之前只登记事件，不提前创建区域。</summary>
    /// <param name="host">区域名称或管理器附加属性发生变化的控件。</param>
    private static void UpdateHost(Control host) {
        if (string.IsNullOrWhiteSpace(GetRegionName(host))) {
            if (Hosts.TryGetValue(host, out var previous)) {
                previous.Dispose();
                Hosts.Remove(host);
            }
            return;
        }
        if (host is not ContentControl && host is not ItemsControl) {
            throw new InvalidOperationException($"区域宿主 '{host.GetType().Name}' 不受支持，请使用 ContentControl 或 ItemsControl。");
        }
        if (!Hosts.TryGetValue(host, out var state)) {
            state = new RegionHost(host);
            Hosts.Add(host, state);
        }
        state.Refresh();
    }

    /// <summary>管理一个控件的区域生命周期与集合订阅，不拥有 DI 视图的释放责任。</summary>
    private sealed class RegionHost : IDisposable {
        private readonly Control _host;
        private IRegionManager? _manager;
        private IRegion? _region;
        private bool _updating;
        private CancellationTokenSource? _playback;
        public bool IsNavigating => _region?.NavigationService.IsNavigating == true;

        public void ResetAnimation() {
            _playback?.Cancel();
            _playback = null;
            if (_region?.NavigationService.IsNavigating == true) StartAnimation();
        }

        private void OnNavigating(object? sender, RegionNavigationEventArgs args) => StartAnimation();

        private void StartAnimation() {
            if (_region is not { } region || GetRegionAnimation(_host) is not { } animation) return;
            _playback?.Cancel();
            var playback = new CancellationTokenSource();
            _playback = playback;
            _ = PlayAsync();

            async Task PlayAsync() {
                try {
                    do {
                        var cycle = animation.PlayOnceAsync(_host, playback.Token);
                        var synchronous = cycle.IsCompleted;
                        await cycle;
                        if (synchronous) break;
                    } while (!playback.IsCancellationRequested && region.NavigationService.IsNavigating);
                } catch (OperationCanceledException) when (playback.IsCancellationRequested) {
                } catch (Exception error) {
                    System.Diagnostics.Trace.TraceError("Region '{0}' animation failed: {1}", region.Name, error);
                } finally {
                    if (ReferenceEquals(_playback, playback)) _playback = null;
                    playback.Dispose();
                }
            }
        }

        /// <summary>订阅逻辑树生命周期，支持视图离开和重新进入页面。</summary>
        /// <param name="host">此状态对象唯一管理的宿主控件。</param>
        public RegionHost(Control host) {
            _host = host;
            host.AttachedToLogicalTree += OnAttached;
            host.DetachedFromLogicalTree += OnDetached;
        }

        /// <summary>进入逻辑树后创建挂载点。</summary>
        /// <param name="sender">触发挂载事件的控件。</param>
        /// <param name="args">控件进入逻辑树的事件信息。</param>
        private void OnAttached(object? sender, LogicalTreeAttachmentEventArgs args) => Refresh();

        /// <summary>离开逻辑树后撤销注册并解除集合订阅。</summary>
        /// <param name="sender">触发卸载事件的控件。</param>
        /// <param name="args">控件离开逻辑树的事件信息。</param>
        private void OnDetached(object? sender, LogicalTreeAttachmentEventArgs args) => Unmount();

        /// <summary>根据当前名称和继承的管理器重新挂载，拒绝覆盖已有内容和区域。</summary>
        public void Refresh() {
            if (!((ILogical)_host).IsAttachedToLogicalTree) { return; }
            if (Design.IsDesignMode) { return; }
            var name = GetRegionName(_host);
            var manager = GetRegionManager(_host) ?? ScaffoldDiCollection.ServiceProvider()?.GetService<IRegionManager>()
                ?? throw new InvalidOperationException("区域挂载前请初始化 MvvmModule 和共享父容器，或显式设置 RegionManager。");
            if (_region?.Name == name && ReferenceEquals(manager, _manager)) { return; }
            Unmount();
            if (string.IsNullOrWhiteSpace(name)) { return; }
            if (_host is ContentControl content && content.IsSet(ContentControl.ContentProperty)) {
                throw new InvalidOperationException("区域宿主不能同时设置 Content 或 Content 绑定。");
            }
            if (_host is ItemsControl items && (items.IsSet(ItemsControl.ItemsSourceProperty) || items.Items.Count != 0)) {
                throw new InvalidOperationException("区域宿主不能同时设置 Items 或 ItemsSource。");
            }
            _manager = manager;
            try {
                _region = manager.CreateRegion(name);
                _region.NavigationService.Navigating += OnNavigating;
                _region.Views.CollectionChanged += OnViewsChanged;
                _region.ActiveViews.CollectionChanged += OnActiveViewsChanged;
                if (_host is ItemsControl itemsHost) { itemsHost.SetCurrentValue(ItemsControl.ItemsSourceProperty, _region.Views); }
                if (_host is SelectingItemsControl selecting) { selecting.SelectionChanged += OnSelectionChanged; }
                if (_region.ActiveViews.Count == 0 && _region.Views.Count > 0) { _region.Activate(_region.Views[0]); }
                Synchronize();
            } catch {
                Unmount();
                throw;
            }
        }

        /// <summary>视图发现首次加入页面时自动激活；其他集合变化仅同步显示。</summary>
        /// <param name="sender">发生变化的区域视图集合。</param>
        /// <param name="args">条目增加、移除或重置的通知；仅新增且无活动页时自动激活首项。</param>
        private void OnViewsChanged(object? sender, NotifyCollectionChangedEventArgs args) {
            if (_region is null) { return; }
            if (args.Action == NotifyCollectionChangedAction.Add && _region.ActiveViews.Count == 0 && _region.Views.Count > 0) {
                _region.Activate(_region.Views[0]);
            }
            Synchronize();
        }

        /// <summary>活动页变化后同步内容或选中项。</summary>
        /// <param name="sender">发生变化的活动视图集合。</param>
        /// <param name="args">活动视图变更通知。</param>
        private void OnActiveViewsChanged(object? sender, NotifyCollectionChangedEventArgs args) => Synchronize();

        /// <summary>将区域活动视图呈现到宿主，避免选中事件递归。</summary>
        private void Synchronize() {
            if (_region is null || _updating) { return; }
            _updating = true;
            try {
                var active = _region.ActiveViews.FirstOrDefault();
                if (_host is ContentControl content) { content.SetCurrentValue(ContentControl.ContentProperty, active); }
                if (_host is SelectingItemsControl selecting) { selecting.SetCurrentValue(SelectingItemsControl.SelectedItemProperty, active); }
            } finally { _updating = false; }
        }

        /// <summary>用户选择列表或标签页时同步活动视图；此操作不是导航，不触发导航确认和日志。</summary>
        /// <param name="sender">订阅了选中项变化的宿主控件。</param>
        /// <param name="args">选择变更事件；忽略从嵌套控件冒泡而来的事件。</param>
        private void OnSelectionChanged(object? sender, SelectionChangedEventArgs args) {
            if (_updating || _region is null || !ReferenceEquals(args.Source, _host)) { return; }
            if (_host is SelectingItemsControl { SelectedItem: { } selected } && _region.Views.Any(view => ReferenceEquals(view, selected))) {
                _region.Activate(selected);
            }
        }

        /// <summary>解除挂载并清空宿主；仅移除自身注册的区域，不释放容器对象。</summary>
        private void Unmount() {
            var region = _region;
            if (region is null) { _manager = null; return; }
            _region = null;
            region.NavigationService.Navigating -= OnNavigating;
            ResetAnimation();
            region.Views.CollectionChanged -= OnViewsChanged;
            region.ActiveViews.CollectionChanged -= OnActiveViewsChanged;
            if (_host is SelectingItemsControl selecting) {
                selecting.SelectionChanged -= OnSelectionChanged;
                selecting.ClearValue(SelectingItemsControl.SelectedItemProperty);
            }
            if (_host is ContentControl content) { content.ClearValue(ContentControl.ContentProperty); }
            if (_host is ItemsControl items) { items.ClearValue(ItemsControl.ItemsSourceProperty); }
            if (_manager!.Regions.ContainsRegionWithName(region.Name) && ReferenceEquals(_manager.Regions[region.Name], region)) {
                _manager.Regions.Remove(region.Name);
            }
            _manager = null;
        }

        /// <summary>撤销挂载并移除逻辑树事件订阅。</summary>
        public void Dispose() {
            Unmount();
            _host.AttachedToLogicalTree -= OnAttached;
            _host.DetachedFromLogicalTree -= OnDetached;
        }
    }
}
