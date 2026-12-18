namespace Scaffold.Common.Utils.HttpUtils;

/// <summary>RestSharp 单次请求设置，不会修改服务默认值。</summary>
/// <example>
/// <code>
/// var options = new RestRequestOptions {
///     Timeout = TimeSpan.FromSeconds(5),
///     BearerToken = accessToken,
///     Headers = new Dictionary&lt;string, string&gt; { ["X-Station"] = "A01" }
/// };
/// var text = await service.GetStringAsync("status", options, cancellationToken);
/// </code>
/// </example>
public sealed class RestRequestOptions {
    internal static RestRequestOptions Default { get; } = new();

    /// <summary>覆盖同名默认头。原始 RestRequest 上显式设置的头优先级最高。</summary>
    public IReadOnlyDictionary<string, string>? Headers { get; init; }

    /// <summary>本次请求的令牌，不含 Bearer 前缀。覆盖服务认证和本次 Headers 中的 Authorization。</summary>
    public string? BearerToken { get; init; }

    /// <summary>本次超时时间。省略时使用 RestSharp 默认配置，指定时须为正数或无限。</summary>
    public TimeSpan? Timeout { get; init; }
}
