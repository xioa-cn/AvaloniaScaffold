using System.Text.Json.Serialization;
using RestSharp;

namespace Scaffold.Common.Utils.HttpUtils;

/// <summary>基于 RestSharp ExecuteAsync 的异步请求实现。动词快捷方法只需传入 Method。</summary>
public abstract class HttpRequestAsyncBaseService : HttpRequestBaseService, IHttpRequestAsyncBaseService {
    /// <summary>初始化异步请求服务。</summary>
    /// <param name="options">RestSharp 客户端配置。</param>
    /// <param name="jsonContext">Native AOT 使用的 JSON 源生成上下文。</param>
    protected HttpRequestAsyncBaseService(RestClientOptions options, JsonSerializerContext? jsonContext)
        : base(options, jsonContext) { }

    /// <inheritdoc/>
    public Task<TResult> RequestAsync<TResult>(string uri, Method method, RestRequestOptions? options = null, CancellationToken token = default) =>
        ReadJsonCoreAsync<TResult>(CreateRequest(uri, method), options ?? RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public Task<TResult> RequestAsync<TBody, TResult>(string uri, Method method, TBody body, RestRequestOptions? options = null, CancellationToken token = default) =>
        ReadJsonCoreAsync<TResult>(CreateRequest(uri, method, body), options ?? RestRequestOptions.Default, token);

    private async Task<TResult> ReadJsonCoreAsync<TResult>(RestRequest request, RestRequestOptions options, CancellationToken token) {
        // 先取得结果类型元数据，避免写操作已经提交后才发现 AOT 上下文缺少响应类型。
        var type = JsonType<TResult>();
        var response = await ExecuteAsync(request, options, token).ConfigureAwait(false);
        return ReadJson(response, type);
    }

    // 普通接口统一检查 HTTP 状态。原始接口直接返回 RestResponse，保留错误响应供业务判断。
    protected async Task<RestResponse> ExecuteAsync(RestRequest request, RestRequestOptions options, CancellationToken token) =>
        EnsureSuccess(await SendRawAsync(request, options, token).ConfigureAwait(false));

    /// <inheritdoc/>
    public Task<RestResponse> SendRawAsync(RestRequest request, CancellationToken token = default) =>
        SendRawAsync(request, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public async Task<RestResponse> SendRawAsync(RestRequest request, RestRequestOptions options, CancellationToken token = default) {
        Prepare(request, options, token);
        var response = await Client.ExecuteAsync(request, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return response;
    }
}
