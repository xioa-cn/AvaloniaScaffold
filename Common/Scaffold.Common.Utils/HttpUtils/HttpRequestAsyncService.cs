using System.Text.Json.Serialization;
using RestSharp;

namespace Scaffold.Common.Utils.HttpUtils;

/// <summary>基于 RestSharp 的异步请求服务。每个实例复用连接池和默认请求头，建议按目标系统和账号分别创建。</summary>
/// <example>
/// <code>
/// using var service = new HttpRequestAsyncService("https://mes.example.com/api/", MesJsonContext.Default);
/// service.SetBearerToken(token);
/// var result = await service.PostAsync&lt;OrderRequest, OrderResult&gt;("orders", order);
/// </code>
/// </example>
public class HttpRequestAsyncService : HttpRequestAsyncBaseService, IHttpRequestAsyncService {
    /// <summary>创建使用完整 URL 的服务。</summary>
    public HttpRequestAsyncService() : this(new RestClientOptions()) { }

    /// <summary>创建使用固定基地址的服务，释放服务时一并释放内部客户端。</summary>
    /// <param name="baseUrl">完整基地址。包含目录时请以斜杠结尾，例如 https://mes.example.com/api/。</param>
    /// <param name="jsonContext">Native AOT 下传入包含请求体和响应类型的源生成上下文，普通运行时默认使用 Web 配置。</param>
    public HttpRequestAsyncService(string baseUrl, JsonSerializerContext? jsonContext = null)
        : this(new RestClientOptions(baseUrl), jsonContext) { }

    /// <summary>根据 RestSharp 配置创建客户端，复用到服务释放。</summary>
    /// <param name="options">客户端配置，可指定基地址、超时、代理等。使用服务认证时不要另设客户端认证。</param>
    /// <param name="jsonContext">Native AOT 下传入所有请求和响应类型的 JSON 源生成上下文。</param>
    public HttpRequestAsyncService(RestClientOptions options, JsonSerializerContext? jsonContext = null)
        : base(options, jsonContext) { }

    /// <inheritdoc/>
    public Task<TResult> GetAsync<TResult>(string uri, CancellationToken token = default) =>
        base.RequestAsync<TResult>(uri, Method.Get, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public Task<TResult> GetAsync<TResult>(string uri, RestRequestOptions options, CancellationToken token = default) =>
        base.RequestAsync<TResult>(uri, Method.Get, options, token);

    /// <inheritdoc/>
    public Task<TResult> PostAsync<TBody, TResult>(string uri, TBody body, CancellationToken token = default) =>
        base.RequestAsync<TBody, TResult>(uri, Method.Post, body, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public Task<TResult> PostAsync<TBody, TResult>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default) =>
        base.RequestAsync<TBody, TResult>(uri, Method.Post, body, options, token);

    /// <inheritdoc/>
    public Task PostAsync<TBody>(string uri, TBody body, CancellationToken token = default) =>
        base.ExecuteAsync(CreateRequest(uri, Method.Post, body), RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public Task PostAsync<TBody>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default) =>
        base.ExecuteAsync(CreateRequest(uri, Method.Post, body), options, token);

    /// <inheritdoc/>
    public Task<TResult> PutAsync<TBody, TResult>(string uri, TBody body, CancellationToken token = default) =>
        base.RequestAsync<TBody, TResult>(uri, Method.Put, body, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public Task<TResult> PutAsync<TBody, TResult>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default) =>
        base.RequestAsync<TBody, TResult>(uri, Method.Put, body, options, token);

    /// <inheritdoc/>
    public Task<TResult> PatchAsync<TBody, TResult>(string uri, TBody body, CancellationToken token = default) =>
        base.RequestAsync<TBody, TResult>(uri, Method.Patch, body, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public Task<TResult> PatchAsync<TBody, TResult>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default) =>
        base.RequestAsync<TBody, TResult>(uri, Method.Patch, body, options, token);

    /// <inheritdoc/>
    public Task<TResult> DeleteAsync<TResult>(string uri, CancellationToken token = default) =>
        base.RequestAsync<TResult>(uri, Method.Delete, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public Task<TResult> DeleteAsync<TResult>(string uri, RestRequestOptions options, CancellationToken token = default) =>
        base.RequestAsync<TResult>(uri, Method.Delete, options, token);

    /// <inheritdoc/>
    public Task DeleteAsync(string uri, CancellationToken token = default) =>
        base.ExecuteAsync(CreateRequest(uri, Method.Delete), RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public Task DeleteAsync(string uri, RestRequestOptions options, CancellationToken token = default) =>
        base.ExecuteAsync(CreateRequest(uri, Method.Delete), options, token);

    /// <inheritdoc/>
    public Task<string> GetStringAsync(string uri, CancellationToken token = default) =>
        GetStringAsync(uri, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public async Task<string> GetStringAsync(string uri, RestRequestOptions options, CancellationToken token = default) =>
        (await base.ExecuteAsync(CreateRequest(uri, Method.Get), options, token).ConfigureAwait(false)).Content ?? string.Empty;

    /// <inheritdoc/>
    public Task<byte[]> GetBytesAsync(string uri, CancellationToken token = default) =>
        GetBytesAsync(uri, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public async Task<byte[]> GetBytesAsync(string uri, RestRequestOptions options, CancellationToken token = default) =>
        (await base.ExecuteAsync(CreateRequest(uri, Method.Get), options, token).ConfigureAwait(false)).RawBytes ?? [];

    /// <inheritdoc/>
    public Task DownloadStreamAsync(string uri, Stream destination, CancellationToken token = default) =>
        DownloadStreamAsync(uri, destination, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public async Task DownloadStreamAsync(string uri, Stream destination, RestRequestOptions options, CancellationToken token = default) {
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite) throw new ArgumentException("目标流不可写。", nameof(destination));
        var request = CreateRequest(uri, Method.Get);
        Prepare(request, options, token);
        using var timer = CreateDownloadTimer(options.Timeout, token);
        var cancellation = timer?.Token ?? token;

        // 只释放 RestSharp 返回的源流，目标流由调用方管理。
        await using var source = await Client.DownloadStreamAsync(request, cancellation).ConfigureAwait(false);
        cancellation.ThrowIfCancellationRequested();
        if (source is null) throw new HttpRequestException("下载失败，服务端未返回可读取的数据流。");
        await source.CopyToAsync(destination, cancellation).ConfigureAwait(false);
    }
}
