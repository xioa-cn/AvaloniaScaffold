namespace Scaffold.Mvvm.Navigation;

/// <summary>描述一次区域导航，合并 URI 查询参数与调用方传递的对象参数。</summary>
public partial class NavigationContext {
    /// <summary>获取执行导航的服务。</summary>
    public IRegionNavigationService NavigationService { get; }
    /// <summary>获取包含查询字符串的原始目标 URI。</summary>
    public Uri Uri { get; }
    /// <summary>获取本次导航独立的参数集合。</summary>
    public NavigationParameters Parameters { get; }

    /// <summary>创建仅包含 URI 查询参数的上下文。</summary>
    /// <param name="navigationService">执行本次导航的区域导航服务，不能为 null。</param>
    /// <param name="uri">目标路由 URI，可携带查询参数和片段，不能为 null。</param>
    public NavigationContext(IRegionNavigationService navigationService, Uri uri) : this(navigationService, uri, null) { }

    /// <summary>先解析查询参数，再追加对象参数；同名参数保留全部值，不相互覆盖。</summary>
    /// <param name="navigationService">执行本次导航的区域导航服务，不能为 null。</param>
    /// <param name="uri">目标路由 URI；查询字符串被解析为参数，片段不参与参数解析。</param>
    /// <param name="navigationParameters">附加对象参数；null 表示没有附加参数，复制条目但不克隆参数对象。</param>
    public NavigationContext(IRegionNavigationService navigationService, Uri uri, NavigationParameters? navigationParameters)
        : this(navigationService, uri, navigationParameters, false) { }

    /// <summary>创建普通上下文或已合并参数的日志快照，避免重放时重复追加查询参数。</summary>
    /// <param name="navigationService">上下文所属的区域导航服务。</param>
    /// <param name="uri">保留在上下文中的原始导航 URI。</param>
    /// <param name="parameters">普通导航的附加参数，或日志重放时已合并的完整参数。</param>
    /// <param name="parametersMerged">true 表示参数已包含 URI 查询参数，不再解析；false 表示先解析 URI 再追加参数。</param>
    internal NavigationContext(IRegionNavigationService navigationService, Uri uri, NavigationParameters? parameters, bool parametersMerged) {
        NavigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));
        Uri = uri ?? throw new ArgumentNullException(nameof(uri));
        var text = uri.OriginalString;
        var fragmentStart = text.IndexOf('#');
        if (fragmentStart >= 0) { text = text[..fragmentStart]; }
        var queryStart = text.IndexOf('?');
        Parameters = new NavigationParameters(!parametersMerged && queryStart >= 0 ? text[queryStart..] : string.Empty);
        if (parameters is not null) { Parameters.FromParameters(parameters); }
    }
}