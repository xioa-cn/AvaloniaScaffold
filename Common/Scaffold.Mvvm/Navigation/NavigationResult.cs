namespace Scaffold.Mvvm.Navigation;

/// <summary>区域导航结果；true 为成功，false 为取消或失败，null 为未确定。</summary>
public partial class NavigationResult {
    /// <summary>获取导航上下文。</summary>
    public NavigationContext Context { get; }
    /// <summary>获取可空的导航完成状态。</summary>
    public bool? Result { get; }
    /// <summary>获取失败异常；正常完成或取消时为 null。</summary>
    public Exception? Error { get; }

    /// <summary>创建成功、取消或未确定状态的导航结果。</summary>
    /// <param name="context">本次导航的上下文，不能为 null。</param>
    /// <param name="result">true 表示成功，false 表示取消或未成功，null 表示未确定状态。</param>
    public NavigationResult(NavigationContext context, bool? result) {
        Context = context ?? throw new ArgumentNullException(nameof(context));
        Result = result;
    }

    /// <summary>创建失败结果，与 Prism 一致将 Result 设为 false 并保存原始异常。</summary>
    /// <param name="context">失败导航的上下文，不能为 null。</param>
    /// <param name="error">导致导航失败的原始异常，不能为 null。</param>
    public NavigationResult(NavigationContext context, Exception error) : this(context, false) {
        Error = error ?? throw new ArgumentNullException(nameof(error));
    }
}