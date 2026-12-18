using System.Text.Json.Serialization;
using RestSharp;

namespace Scaffold.Common.Utils.HttpUtils;

/// <summary>通过 RestSharp 同步 API 发送请求。会阻塞当前线程，请避免在界面线程调用。</summary>
public class HttpRequestService : HttpRequestSyncBaseService, IHttpRequestService {
    /// <summary>创建使用完整 URL 的服务。</summary>
    public HttpRequestService() : this(new RestClientOptions()) { }

    /// <summary>创建使用固定基地址的服务，释放服务时一并释放内部客户端。</summary>
    /// <param name="baseUrl">完整基地址。包含目录时请以斜杠结尾，例如 https://mes.example.com/api/。</param>
    /// <param name="jsonContext">Native AOT 下传入包含请求体和响应类型的源生成上下文，普通运行时默认使用 Web 配置。</param>
    public HttpRequestService(string baseUrl, JsonSerializerContext? jsonContext = null)
        : this(new RestClientOptions(baseUrl), jsonContext) { }

    /// <summary>根据 RestSharp 配置创建客户端，复用到服务释放。</summary>
    /// <param name="options">客户端配置，可指定基地址、超时、代理等。使用服务认证时不要另设客户端认证。</param>
    /// <param name="jsonContext">Native AOT 下传入所有请求和响应类型的 JSON 源生成上下文。</param>
    public HttpRequestService(RestClientOptions options, JsonSerializerContext? jsonContext = null)
        : base(options, jsonContext) { }

    /// <inheritdoc/>
    public TResult Get<TResult>(string uri, CancellationToken token = default) =>
        base.Request<TResult>(uri, Method.Get, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public TResult Get<TResult>(string uri, RestRequestOptions options, CancellationToken token = default) =>
        base.Request<TResult>(uri, Method.Get, options, token);

    /// <inheritdoc/>
    public TResult Post<TBody, TResult>(string uri, TBody body, CancellationToken token = default) =>
        base.Request<TBody, TResult>(uri, Method.Post, body, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public TResult Post<TBody, TResult>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default) =>
        base.Request<TBody, TResult>(uri, Method.Post, body, options, token);

    /// <inheritdoc/>
    public void Post<TBody>(string uri, TBody body, CancellationToken token = default) =>
        base.Execute(CreateRequest(uri, Method.Post, body), RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public void Post<TBody>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default) =>
        base.Execute(CreateRequest(uri, Method.Post, body), options, token);

    /// <inheritdoc/>
    public TResult Put<TBody, TResult>(string uri, TBody body, CancellationToken token = default) =>
        base.Request<TBody, TResult>(uri, Method.Put, body, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public TResult Put<TBody, TResult>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default) =>
        base.Request<TBody, TResult>(uri, Method.Put, body, options, token);

    /// <inheritdoc/>
    public TResult Patch<TBody, TResult>(string uri, TBody body, CancellationToken token = default) =>
        base.Request<TBody, TResult>(uri, Method.Patch, body, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public TResult Patch<TBody, TResult>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default) =>
        base.Request<TBody, TResult>(uri, Method.Patch, body, options, token);

    /// <inheritdoc/>
    public TResult Delete<TResult>(string uri, CancellationToken token = default) =>
        base.Request<TResult>(uri, Method.Delete, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public TResult Delete<TResult>(string uri, RestRequestOptions options, CancellationToken token = default) =>
        base.Request<TResult>(uri, Method.Delete, options, token);

    /// <inheritdoc/>
    public void Delete(string uri, CancellationToken token = default) =>
        base.Execute(CreateRequest(uri, Method.Delete), RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public void Delete(string uri, RestRequestOptions options, CancellationToken token = default) =>
        base.Execute(CreateRequest(uri, Method.Delete), options, token);

    /// <inheritdoc/>
    public string GetString(string uri, CancellationToken token = default) =>
        GetString(uri, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public string GetString(string uri, RestRequestOptions options, CancellationToken token = default) =>
        base.Execute(CreateRequest(uri, Method.Get), options, token).Content ?? string.Empty;

    /// <inheritdoc/>
    public byte[] GetBytes(string uri, CancellationToken token = default) =>
        GetBytes(uri, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public byte[] GetBytes(string uri, RestRequestOptions options, CancellationToken token = default) =>
        base.Execute(CreateRequest(uri, Method.Get), options, token).RawBytes ?? [];

    /// <inheritdoc/>
    public void DownloadStream(string uri, Stream destination, CancellationToken token = default) =>
        DownloadStream(uri, destination, RestRequestOptions.Default, token);

    /// <inheritdoc/>
    public void DownloadStream(string uri, Stream destination, RestRequestOptions options, CancellationToken token = default) {
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite) throw new ArgumentException("目标流不可写。", nameof(destination));
        var request = CreateRequest(uri, Method.Get);
        Prepare(request, options, token);
        using var timer = CreateDownloadTimer(options.Timeout, token);
        var cancellation = timer?.Token ?? token;

        // 只释放 RestSharp 返回的源流，目标流由调用方管理。
        using var source = Client.DownloadStream(request, cancellation);
        cancellation.ThrowIfCancellationRequested();
        if (source is null) throw new HttpRequestException("下载失败，服务端未返回可读取的数据流。");
        // 同步 CopyTo 不接收取消令牌，分块读取可在两次读写之间响应取消。
        var buffer = new byte[81920];
        while (true) {
            cancellation.ThrowIfCancellationRequested();
            var count = source.Read(buffer, 0, buffer.Length);
            if (count == 0) break;
            cancellation.ThrowIfCancellationRequested();
            destination.Write(buffer, 0, count);
        }
    }
}
