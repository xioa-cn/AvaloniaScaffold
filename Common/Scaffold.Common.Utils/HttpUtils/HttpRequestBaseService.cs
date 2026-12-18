using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using RestSharp;
using RestSharp.Authenticators;
using RestSharp.Serializers.Json;

namespace Scaffold.Common.Utils.HttpUtils;

/// <summary>管理一个服务实例的 RestClient、认证、请求头和 JSON 配置。同步与异步派生类分别负责发送。</summary>
public abstract class HttpRequestBaseService : IHttpRequestBaseService {
    /// <summary>当前服务独占的客户端，由基类统一释放。</summary>
    protected RestClient Client { get; }
    private readonly JsonSerializerContext? _context;
    private readonly Dictionary<string, string> _headers = new(StringComparer.OrdinalIgnoreCase);
    private IAuthenticator? _authenticator;
    private bool _disposed;

    /// <summary>根据 RestSharp 配置创建客户端，复用到服务释放。</summary>
    /// <param name="options">客户端配置，可指定基地址、超时、代理等。使用服务认证时不要另设客户端认证。</param>
    /// <param name="jsonContext">Native AOT 下传入所有请求和响应类型的 JSON 源生成上下文。</param>
    protected HttpRequestBaseService(RestClientOptions options, JsonSerializerContext? jsonContext = null) {
        ArgumentNullException.ThrowIfNull(options);
        _context = jsonContext;
        Client = new RestClient(options, configureSerialization: serializers => {
            // 原始 RestRequest.AddJsonBody 也使用调用方注册的类型。纯文本和下载无需 JSON 上下文。
            if (jsonContext is not null) serializers.UseSystemTextJson(jsonContext.Options);
        });
    }

    /// <inheritdoc/>
    public void SetBasicAuth(string userName, string password) {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ArgumentNullException.ThrowIfNull(password);
        if (userName.Contains(':')) throw new ArgumentException("Basic 用户名不能包含冒号。", nameof(userName));
        SetAuthenticator(new HttpBasicAuthenticator(userName, password, Encoding.UTF8));
    }

    /// <inheritdoc/>
    public void SetBearerToken(string token) {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        SetAuthenticator(new JwtAuthenticator(token));
    }

    private void SetAuthenticator(IAuthenticator authenticator) {
        lock (_headers) {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _headers.Remove("Authorization");
            _authenticator = authenticator;
        }
    }

    /// <inheritdoc/>
    public void ClearAuth() => RemoveDefaultHeader("Authorization");

    /// <inheritdoc/>
    public void SetDefaultHeader(string name, string value) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(value);
        if (name.Contains(':') || name.Any(char.IsWhiteSpace) || value.Contains('\r') || value.Contains('\n'))
            throw new ArgumentException("请求头名称或值不合法。");
        lock (_headers) {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (name.Equals("Authorization", StringComparison.OrdinalIgnoreCase)) _authenticator = null;
            _headers[name] = value;
        }
    }

    /// <inheritdoc/>
    public void RemoveDefaultHeader(string name) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        lock (_headers) {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (name.Equals("Authorization", StringComparison.OrdinalIgnoreCase)) _authenticator = null;
            _headers.Remove(name);
        }
    }

    /// <inheritdoc/>
    public void ClearDefaultHeaders() {
        lock (_headers) {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _headers.Clear();
            _authenticator = null;
        }
    }

    /// <inheritdoc/>
    public RestRequest CreateRequest(string uri, Method method) {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new RestRequest(uri, method);
    }

    /// <inheritdoc/>
    public RestRequest CreateRequest<TBody>(string uri, Method method, TBody body) {
        var request = CreateRequest(uri, method);
        var json = JsonSerializer.Serialize(body, JsonType<TBody>());
        return request.AddStringBody(json, DataFormat.Json);
    }

    // 通过显式类型元数据读写 JSON。提供了源生成上下文时，缺少映射就直接报错，避免 AOT 下回退到反射。
    protected JsonTypeInfo<T> JsonType<T>() {
        if (_context?.GetTypeInfo(typeof(T)) is JsonTypeInfo<T> info) return info;
        // Native AOT 发布时会裁掉反射分支。未传上下文的普通 .NET 应用保留 Web 默认行为。
        if (_context is null && JsonSerializer.IsReflectionEnabledByDefault)
            return (JsonTypeInfo<T>)JsonSerializerOptions.Web.GetTypeInfo(typeof(T));
        throw new NotSupportedException($"请提供 JSON 源生成上下文并注册类型 {typeof(T)}。");
    }

    // 先检查传输结果，再解析 JSON。无返回值的接口不走反序列化，允许 204。
    protected static TResult ReadJson<TResult>(RestResponse response, JsonTypeInfo<TResult> type) {
        if (string.IsNullOrWhiteSpace(response.Content))
            throw new InvalidDataException("服务端未返回 JSON 响应体。");
        return JsonSerializer.Deserialize(response.Content, type)
            ?? throw new InvalidDataException("服务端返回了 JSON null。");
    }

    protected static RestResponse EnsureSuccess(RestResponse response) {
        // RestSharp 对 404 也可能返回 Completed，必须同时判断 HTTP 状态码。
        if (response.ResponseStatus == ResponseStatus.TimedOut)
            throw new TimeoutException("HTTP 请求超时。", response.ErrorException);
        if (!response.IsSuccessful) {
            var code = response.StatusCode;
            throw new HttpRequestException(code == 0 ? "HTTP 请求发送失败。" : $"HTTP 请求失败，状态码 {(int)code}。",
                response.ErrorException, code == 0 ? null : code);
        }
        return response;
    }

    // 下载超时包含将响应流复制到目标流的时间。未设置时，不额外创建定时器。
    protected static CancellationTokenSource? CreateDownloadTimer(TimeSpan? timeout, CancellationToken token) {
        if (timeout is null || timeout == Timeout.InfiniteTimeSpan) return null;
        var timer = CancellationTokenSource.CreateLinkedTokenSource(token);
        timer.CancelAfter(timeout.Value);
        return timer;
    }

    protected void Prepare(RestRequest request, RestRequestOptions options, CancellationToken token) {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(options);
        if (options.Timeout is { } timeout) {
            if (timeout != Timeout.InfiniteTimeSpan && (timeout <= TimeSpan.Zero || timeout.TotalMilliseconds > uint.MaxValue - 1))
                throw new ArgumentOutOfRangeException(nameof(options), "请求超时时间超出有效范围。");
            request.Timeout ??= timeout;
        }

        // 锁内只复制当前配置，网络请求互不阻塞。认证器和请求头必须取自同一份快照。
        Dictionary<string, string> headers;
        IAuthenticator? auth;
        lock (_headers) {
            ObjectDisposedException.ThrowIf(_disposed, this);
            headers = new(_headers, StringComparer.OrdinalIgnoreCase);
            auth = _authenticator;
        }

        if (options.Headers is not null)
            foreach (var pair in options.Headers) headers[pair.Key] = pair.Value;
        if (options.BearerToken is { } bearer) {
            ArgumentException.ThrowIfNullOrWhiteSpace(bearer);
            headers.Remove("Authorization");
            auth = new JwtAuthenticator(bearer);
        }

        // 调用方在 RestRequest 中显式设置的头和认证优先，避免同一个请求附带两个 Authorization。
        if (headers.ContainsKey("Authorization")) auth = null;
        if (request.Authenticator is not null) headers.Remove("Authorization");
        foreach (var parameter in request.Parameters) {
            if (parameter.Type != ParameterType.HttpHeader || parameter.Name is not { } name) continue;
            headers.Remove(name);
            if (name.Equals("Authorization", StringComparison.OrdinalIgnoreCase)) auth = null;
        }
        request.Authenticator ??= auth;
        foreach (var (name, value) in headers) request.AddHeader(name, value);
    }

    /// <summary>所有请求完成后释放内部 RestClient 和认证信息。重复调用不会重复释放。</summary>
    public virtual void Dispose() {
        // 和请求配置使用同一把锁，防止释放之后再次保存认证信息。底层资源在锁外释放。
        lock (_headers) {
            if (_disposed) return;
            _disposed = true;
            _headers.Clear();
            _authenticator = null;
        }
        Client.Dispose();
        GC.SuppressFinalize(this);
    }
}
