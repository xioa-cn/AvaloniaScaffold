using Scaffold.Mvvm.Navigation;

namespace Scaffold.Mvvm.Region;

public class RegionNavigationFailedEventArgs {
    public NavigationContext NavigationContext { get; }
    public Exception Error { get; }
    public NavigationResult Result { get; }
    /// <summary>创建携带上下文、异常和结果的失败事件参数。</summary>
    public RegionNavigationFailedEventArgs(NavigationContext context, Exception ex, NavigationResult result)
    {
        NavigationContext = context;
        Error = ex;
        Result = result;
    }
}