using System.Text.Json.Serialization;
using RestSharp;

namespace Scaffold.Common.Utils.HttpUtils;

/// <summary>基于 RestSharp Execute 的同步请求实现。动词快捷方法只需传入 Method。</summary>
public abstract class HttpRequestSyncBaseService : HttpRequestBaseService, IHttpRequestSyncBaseService {
    /// <summary>初始化同步请求服务。</summary>
    /// <param name="options">RestSharp 客户端配置。</param>
    /// <param name="jsonContext">Native AOT 使用的 JSON 源生成上下文。</param>
    protected HttpRequestSyncBaseService(RestClientOptions options, JsonSerializerContext? jsonContext)
        : base(options, jsonContext) { }

    /// <inheritdoc/>
    public TResult Request<TResult>(string uri, Method method, RestRequestOptions? options = null, CancellationToken token = default) =>
        ReadJsonCore<TResult>(CreateRequest(uri, method), options ?? RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public TResult Request<TBody, TResult>(string uri, Method method, TBody body, RestRequestOptions? options = null, CancellationToken token = default) =>
        ReadJsonCore<TResult>(CreateRequest(uri, method, body), options ?? RestRequestOptions.Default, token);

    private TResult ReadJsonCore<TResult>(RestRequest request, RestRequestOptions options, CancellationToken token) {
        // 先取得结果类型元数据，避免写操作已经提交后才发现 AOT 上下文缺少响应类型。
        var type = JsonType<TResult>();
        var response = Execute(request, options, token);
        return ReadJson(response, type);
    }

    // 普通接口统一检查 HTTP 状态。原始接口直接返回 RestResponse，保留错误响应供业务判断。
    protected RestResponse Execute(RestRequest request, RestRequestOptions options, CancellationToken token) =>
        EnsureSuccess(SendRaw(request, options, token));

    /// <inheritdoc/>
    public RestResponse SendRaw(RestRequest request, CancellationToken token = default) =>
        SendRaw(request, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public RestResponse SendRaw(RestRequest request, RestRequestOptions options, CancellationToken token = default) {
        Prepare(request, options, token);
        // 当前 RestSharp 的同步 Execute 无取消令牌重载。发送后保留真实结果，避免误报写入被取消。
        token.ThrowIfCancellationRequested();
        return Client.Execute(request);
    }
}
