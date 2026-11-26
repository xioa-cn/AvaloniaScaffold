namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

public partial class MvvmDocsTopLevelViewModel {
    private static DocsSection[] InheritedMethods() => [
        new("基类方法如何读", "以下按用途列出 TopLevel 从基类取得的公开和受保护方法。同签名在多个基类重写时只列一次；已在正文说明的重写不重复。无参方法以 () 标出。On 开头通常是覆写点，参数由框架传入，不是应用发起操作的入口。实例方法作用于当前宿主，附加属性的静态访问器则要求显式传目标。"),
        new("ContentControl、TemplatedControl 和 Control：模板与控件生命周期", "RegisterContentPresenter(presenter) 尝试登记模板的内容呈现器。ApplyTemplate() 应用当前模板；OnTemplateChanged(e) 响应模板变更。GetIsTemplateFocusTarget(control) / SetIsTemplateFocusTarget(control, value) 查询或标记模板内的焦点目标，GetTemplateFocusTarget() 返回当前控件选用的目标。OnLoaded(e)、OnUnloaded(e) 响应加载与卸载，OnSizeChanged(e) 读取此次尺寸变化。OnCreateAutomationPeer() 为辅助功能创建与当前控件对应的自动化对象。",
            """
            RegisterContentPresenter(ContentPresenter presenter)
            ApplyTemplate()
            OnTemplateChanged(AvaloniaPropertyChangedEventArgs e)
            GetIsTemplateFocusTarget(Control control)
            SetIsTemplateFocusTarget(Control control, bool value)
            GetTemplateFocusTarget()
            OnLoaded(RoutedEventArgs e)
            OnUnloaded(RoutedEventArgs e)
            OnSizeChanged(SizeChangedEventArgs e)
            OnCreateAutomationPeer()
            """, "Text"),
        new("InputElement：焦点、键盘和指针", "Focus 可以不传参数；需要区分输入来源时传 NavigationMethod 和 KeyModifiers。Getting/Losing 是焦点改变前，Got/Lost 是改变后。键盘、文本和指针事件不是同一种参数：从 KeyEventArgs 取键、从 TextInputEventArgs 取文本，从指针参数用 GetPosition(this) 取得本地坐标。Tapped、DoubleTapped、RightTapped 和 Holding 是识别后的手势。两个 Holding 设置方法传目标元素和是否启用，读取方法只传目标。UpdateIsEffectivelyEnabled() 重新计算实际启用状态。",
            """
            Focus(NavigationMethod method, KeyModifiers keyModifiers)
            OnAccessKey(RoutedEventArgs e)
            OnGettingFocus(FocusChangingEventArgs e) / OnLosingFocus(FocusChangingEventArgs e)
            OnGotFocus(FocusChangedEventArgs e) / OnLostFocus(FocusChangedEventArgs e)
            OnKeyDown(KeyEventArgs e) / OnKeyUp(KeyEventArgs e)
            OnTextInput(TextInputEventArgs e)
            OnPointerEntered(PointerEventArgs e) / OnPointerExited(PointerEventArgs e) / OnPointerMoved(PointerEventArgs e)
            OnPointerPressed(PointerPressedEventArgs e) / OnPointerReleased(PointerReleasedEventArgs e)
            OnPointerCaptureLost(PointerCaptureLostEventArgs e) / OnPointerWheelChanged(PointerWheelEventArgs e)
            OnTapped(TappedEventArgs e) / OnDoubleTapped(TappedEventArgs e) / OnRightTapped(TappedEventArgs e)
            OnHolding(HoldingRoutedEventArgs e)
            GetIsHoldingEnabled(StyledElement element) / SetIsHoldingEnabled(StyledElement element, bool value)
            GetIsHoldWithMouseEnabled(StyledElement element) / SetIsHoldWithMouseEnabled(StyledElement element, bool value)
            UpdateIsEffectivelyEnabled()
            """, "Text"),
        new("InputElement：键盘导航的候选焦点", "四个 Get 方法分别返回下一项、上一项、首个和末个可聚焦元素。两个 Process 回调接收当前焦点和候选目标，isReverse 表示反向导航，didCycleFocusAtRootVisual 表示是否已在根部循环，overridenCandidateTabStopElement 是已被重写的候选项。通过 out newTabStop 返回新的候选元素。不要手动调用这些钩子来模拟按 Tab。",
            """
            GetNextTabStopOverride() / GetPreviousTabStopOverride()
            GetFirstFocusableElementOverride() / GetLastFocusableElementOverride()
            ProcessTabStopOverride(IInputElement focusedElement, IInputElement candidateTabStopElement,
                bool isReverse, bool didCycleFocusAtRootVisual, out IInputElement newTabStop)
            ProcessCandidateTabStopOverride(IInputElement focusedElement, IInputElement candidateTabStopElement,
                IInputElement overridenCandidateTabStopElement, bool isReverse, out IInputElement newTabStop)
            """, "Text"),
        new("Interactive：订阅和发送路由事件", "AddHandler 接收事件标识、处理委托、路由阶段及是否接收已处理事件。泛型重载会检查事件参数类型。RemoveHandler 传同一事件和原委托；订阅时若用 lambda，请保存委托以便解除。RaiseEvent 传已指定 RoutedEvent 的事件参数；BuildEventRoute 按事件标识构造传播路径。",
            """
            AddHandler(RoutedEvent routedEvent, Delegate handler, RoutingStrategies routes, bool handledEventsToo)
            AddHandler<TEventArgs>(RoutedEvent<TEventArgs> routedEvent, EventHandler<TEventArgs> handler, RoutingStrategies routes, bool handledEventsToo)
            RemoveHandler(RoutedEvent routedEvent, Delegate handler)
            RemoveHandler<TEventArgs>(RoutedEvent<TEventArgs> routedEvent, EventHandler<TEventArgs> handler)
            RaiseEvent(RoutedEventArgs e) / BuildEventRoute(RoutedEvent e)
            """, "Text"),
        new("Layoutable 与 Visual：布局和绘制", "Measure 传可用尺寸，Arrange 传最终位置和尺寸。派生控件通常覆写 MeasureOverride 返回期望大小，覆写 ArrangeOverride 安排子控件。InvalidateMeasure、InvalidateArrange 和 InvalidateVisual 分别请求重新测量、排列、绘制；UpdateLayout 执行待处理布局，不应当成每帧刷新接口。Affects 系列由控件类型登记影响对应阶段的 Avalonia 属性。Render 使用框架提供的绘图上下文，不要将其保存到下一帧。FlowDirection 静态方法读取或设置指定 Visual 的阅读方向。",
            """
            Measure(Size availableSize) / MeasureCore(Size availableSize) / MeasureOverride(Size availableSize)
            Arrange(Rect rect) / ArrangeCore(Rect finalRect) / ArrangeOverride(Size finalSize)
            InvalidateMeasure() / OnMeasureInvalidated() / InvalidateArrange() / UpdateLayout()
            AffectsMeasure<T>(params AvaloniaProperty[] properties) / AffectsArrange<T>(params AvaloniaProperty[] properties)
            InvalidateVisual() / Render(DrawingContext context) / AffectsRender<T>(params AvaloniaProperty[] properties)
            GetFlowDirection(Visual visual) / SetFlowDirection(Visual visual, FlowDirection value)
            """, "Text"),
        new("Visual 与 StyledElement：树、资源和初始化", "逻辑树与视觉树不是同一棵树；根据需要覆写对应的 Attached 或 Detached 方法并保留基类处理。VisualParentChanged 收到新旧父对象；集合变更参数记录增删等操作。BeginInit 与 EndInit 成对标记初始化，InitializeIfNeeded 按需初始化，OnInitialized 响应完成。ApplyStyling 应用样式；TryGetResource 传资源键、主题（可为 null）和 out 变量，成功后再使用返回值。三个 DataContext 方法分别对应上下文开始更新、发生变化和结束更新。",
            """
            OnAttachedToVisualTreeCore(VisualTreeAttachmentEventArgs e) / OnDetachedFromVisualTreeCore(VisualTreeAttachmentEventArgs e)
            OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) / OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
            OnVisualParentChanged(Visual? oldParent, Visual? newParent)
            LogicalChildrenCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
            OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e) / OnDetachedFromLogicalTree(LogicalTreeAttachmentEventArgs e)
            BeginInit() / EndInit() / InitializeIfNeeded() / OnInitialized() / ApplyStyling()
            TryGetResource(object key, ThemeVariant? theme, out object? value)
            OnDataContextBeginUpdate() / OnDataContextChanged(EventArgs e) / OnDataContextEndUpdate()
            """, "Text"),
        new("AvaloniaObject：线程、属性值和通知", "CheckAccess 返回是否在对象所属线程；VerifyAccess 不满足时抛错。属性参数传注册标识，例如 Visual.OpacityProperty，不传字符串。GetValue 读有效值；GetBaseValue 读不含动画的基值。IsSet 检查是否设值，IsAnimating 检查动画。SetValue 可指定优先级；直接属性没有优先级参数。SetCurrentValue 改当前值而不替换现有绑定来源；ClearValue 清除本地值，CoerceValue 重新执行强制取值逻辑。直接属性实现可通过 SetAndRaise 传 ref 后备字段，或通过 RaisePropertyChanged 报告新旧值。验证回调接收属性、验证状态和可能的异常。",
            """
            CheckAccess() / VerifyAccess()
            GetValue(AvaloniaProperty property) / GetValue<T>(StyledProperty<T> property) / GetValue<T>(DirectPropertyBase<T> property)
            GetBaseValue<T>(StyledProperty<T> property) / IsSet(AvaloniaProperty property) / IsAnimating(AvaloniaProperty property)
            SetValue(AvaloniaProperty property, object? value, BindingPriority priority)
            SetValue<T>(StyledProperty<T> property, T value, BindingPriority priority) / SetValue<T>(DirectPropertyBase<T> property, T value)
            SetCurrentValue(AvaloniaProperty property, object? value) / SetCurrentValue<T>(StyledProperty<T> property, T value)
            ClearValue(AvaloniaProperty property) / ClearValue<T>(AvaloniaProperty<T> property)
            ClearValue<T>(StyledProperty<T> property) / ClearValue<T>(DirectPropertyBase<T> property)
            CoerceValue(AvaloniaProperty property) / OnPropertyChangedCore(AvaloniaPropertyChangedEventArgs change)
            SetAndRaise<T>(DirectPropertyBase<T> property, ref T field, T value)
            RaisePropertyChanged<T>(DirectPropertyBase<T> property, T oldValue, T newValue)
            UpdateDataValidation(AvaloniaProperty property, BindingValueType state, Exception? error)
            """, "Text"),
        new("AvaloniaObject.Bind：为宿主属性绑定来源", "第一个参数永远是目标属性。第二个参数要么是 BindingBase 对象，要么是按时间提供值的 IObservable。泛型 T 与目标属性值类型一致；BindingValue<T> 用于同时携带绑定状态。StyledProperty 可接收优先级，DirectProperty 没有优先级参数。不要将某次读取到的普通字符串当作 observable。",
            """
            Bind(AvaloniaProperty property, BindingBase binding)
            Bind(AvaloniaProperty property, IObservable<object?> source, BindingPriority priority)
            Bind<T>(StyledProperty<T> property, IObservable<object?> source, BindingPriority priority)
            Bind<T>(StyledProperty<T> property, IObservable<T> source, BindingPriority priority)
            Bind<T>(StyledProperty<T> property, IObservable<BindingValue<T>> source, BindingPriority priority)
            Bind<T>(DirectPropertyBase<T> property, IObservable<object?> source)
            Bind<T>(DirectPropertyBase<T> property, IObservable<T> source)
            Bind<T>(DirectPropertyBase<T> property, IObservable<BindingValue<T>> source)
            """, "Text"),
        new("System.Object：通用成员", "GetType() 获取运行时类型；ToString() 获取文本描述；GetHashCode() 获取散列码，不是窗口 ID。Equals(object? obj) 与静态 Equals(object? objA, object? objB) 用于相等判断；静态 ReferenceEquals(object? objA, object? objB) 判断是否同一实例。受保护的 MemberwiseClone() 是浅拷贝，不应拿来克隆原生窗口；Finalize() 由运行时管理，不是关闭或释放窗口的业务入口。")
    ];
}
