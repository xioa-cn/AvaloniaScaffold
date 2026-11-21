using Avalonia;
using Avalonia.Controls;

namespace Scaffold.Mvvm.Desktops;

/// <summary>
/// 提供窗口操作能力，通过指定或切换当前目标窗口，操作不同的窗口实例。
/// </summary>
/// <remarks>
/// 操作前应先指定目标窗口；各操作针对当前的 <see cref="Window" />。
/// 同步方法须在 UI 线程调用，异步方法负责调度到 UI 线程。
/// 异步操作等待执行期间若目标窗口被切换或关闭，操作将失败，不会作用于新窗口。
/// </remarks>
public interface IDesktopToplevel {
    /// <summary>
    /// 指定当前操作的目标窗口，并解除对上一个目标窗口的事件监听和拖动处理。
    /// </summary>
    /// <param name="window">要操作的窗口实例，不能为 null。</param>
    /// <returns>传入的目标窗口实例。</returns>
    void Window(Func<Window> func);

    void SetContent(Control content);

    WindowDecorations SetDecorations(WindowDecorations decorations);
    

    /// <summary>
    /// 修改当前目标窗口的尺寸。
    /// </summary>
    /// <param name="size">目标宽度和高度，单位为设备无关像素。</param>
    void ChangeSize(Size size);

    /// <summary>
    /// 异步修改当前目标窗口的尺寸。
    /// </summary>
    /// <param name="size">目标宽度和高度，单位为设备无关像素。</param>
    /// <returns>表示尺寸修改操作的任务。</returns>
    Task ChangeSizeAsync(Size size);

    /// <summary>
    /// 设置当前目标窗口的状态。
    /// </summary>
    /// <param name="state">目标状态，例如正常、最小化、最大化或全屏。</param>
    void SetWindowState(WindowState state);

    /// <summary>
    /// 异步设置当前目标窗口的状态。
    /// </summary>
    /// <param name="state">目标状态，例如正常、最小化、最大化或全屏。</param>
    /// <returns>表示窗口状态设置操作的任务。</returns>
    Task SetWindowStateAsync(WindowState state);

    /// <summary>
    /// 请求关闭当前目标窗口。
    /// </summary>
    void Close();

    /// <summary>
    /// 异步请求关闭当前目标窗口。
    /// </summary>
    /// <returns>表示关闭请求操作的任务。</returns>
    Task CloseAsync();

    /// <summary>
    /// 获取当前目标窗口的尺寸。
    /// </summary>
    /// <returns>窗口客户区的实际宽度和高度，单位为设备无关像素。</returns>
    Size GetCurrentSize();

    /// <summary>
    /// 获取当前目标窗口在屏幕上的位置。
    /// </summary>
    /// <returns>窗口的屏幕坐标，单位为物理像素。</returns>
    PixelPoint GetCurrentPosition();

    /// <summary>
    /// 获取当前目标窗口的状态。
    /// </summary>
    /// <returns>窗口当前的正常、最小化、最大化或全屏状态。</returns>
    WindowState GetCurrentState();

    /// <summary>
    /// 设置当前目标窗口是否置顶。
    /// </summary>
    /// <param name="isTopmost">为 true 时置顶；为 false 时取消置顶。</param>
    void SetTopmost(bool isTopmost);

    /// <summary>
    /// 异步设置当前目标窗口是否置顶。
    /// </summary>
    /// <param name="isTopmost">为 true 时置顶；为 false 时取消置顶。</param>
    /// <returns>表示窗口置顶设置操作的任务。</returns>
    Task SetTopmostAsync(bool isTopmost);

    /// <summary>
    /// 设置当前目标窗口是否启用未处理的客户区左键拖动，不改变系统标题栏的拖动行为。
    /// </summary>
    /// <param name="enable">为 true 时注册客户区拖动处理；为 false 时移除该处理。</param>
    void SetDraggable(bool enable);

    /// <summary>
    /// 异步设置当前目标窗口是否启用未处理的客户区左键拖动，不改变系统标题栏的拖动行为。
    /// </summary>
    /// <param name="enable">为 true 时注册客户区拖动处理；为 false 时移除该处理。</param>
    /// <returns>表示窗口拖动设置操作的任务。</returns>
    Task SetDraggableAsync(bool enable);

    /// <summary>
    /// 设置当前目标窗口是否显示在任务栏中。
    /// </summary>
    /// <param name="show">为 true 时显示在任务栏中；为 false 时不显示。</param>
    void SetShowInTaskbar(bool show);

    /// <summary>
    /// 设置当前目标窗口是否参与输入命中测试。
    /// </summary>
    /// <param name="hitTest">为 true 时参与命中测试；为 false 时不参与命中测试。</param>
    void SetIsHitTestVisible(bool hitTest);

    /// <summary>
    /// 当前目标窗口正在关闭时触发。
    /// </summary>
    event Action? WindowClosing;

    /// <summary>
    /// 当前目标窗口的尺寸发生变化时触发。
    /// </summary>
    event Action? WindowResized;

    /// <summary>
    /// 当前目标窗口的状态发生变化时触发。
    /// </summary>
    event Action? WindowStateChanged;
}