using RestSharp;

namespace Scaffold.Common.Utils.HttpUtils;

/// <summary>设置当前服务实例的认证信息。不同账号应使用不同实例。</summary>
public interface IHttpRequestAuthService {
    /// <summary>设置 Basic 认证，替换原来的 Authorization 请求头。请通过 HTTPS 发送。</summary>
    /// <param name="userName">用户名，不能包含冒号。</param>
    /// <param name="password">密码，按 UTF-8 编码。</param>
    void SetBasicAuth(string userName, string password);

    /// <summary>设置 Bearer 认证，替换原来的 Authorization 请求头。</summary>
    /// <param name="token">令牌原文，无需添加 Bearer 前缀。</param>
    void SetBearerToken(string token);

    /// <summary>移除本服务设置的 Authorization。</summary>
    void ClearAuth();
}

/// <summary>配置当前服务的默认请求头。</summary>
public interface IHttpRequestHeaderConfigureService {
    /// <summary>添加或更新当前实例的默认请求头，名称不区分大小写。</summary>
    /// <param name="name">请求头名称，例如 X-Device-Id。</param>
    /// <param name="value">请求头的值，不能包含换行符。</param>
    void SetDefaultHeader(string name, string value);

    /// <summary>移除指定默认请求头，名称不存在时不做处理。</summary>
    /// <param name="name">请求头名称，例如 X-Device-Id。</param>
    void RemoveDefaultHeader(string name);

    /// <summary>清除本服务设置的全部默认请求头，包括认证。</summary>
    void ClearDefaultHeaders();
}

/// <summary>同步和异步服务共用的认证、默认请求头和释放约定。所有请求结束后再释放服务。</summary>
/// <remarks>
/// 手动创建的实例使用 using 或调用 Dispose。由依赖注入容器创建并管理的实例由容器释放。
/// 服务会释放自己的 RestClient 和下载源流，下载目标流始终由调用方释放。
/// </remarks>
public interface IHttpRequestBaseService : IHttpRequestAuthService, IHttpRequestHeaderConfigureService, IDisposable {
    /// <summary>根据 Method 创建无请求体的 RestSharp 请求。只构建消息，不发送。</summary>
    /// <param name="uri">完整地址或相对于基地址的路径。</param>
    /// <param name="method">实际 HTTP 方法，例如 Method.Get、Method.Delete 或 Method.Head。</param>
    /// <returns>可继续添加查询参数和请求头的独立请求。发送时再合并实例和单次配置。</returns>
    RestRequest CreateRequest(string uri, Method method);

    /// <summary>根据 Method 创建 JSON 请求。使用当前服务的 JSON 元数据序列化请求体。</summary>
    /// <typeparam name="TBody">请求体类型，Native AOT 下须注册到源生成上下文。</typeparam>
    /// <param name="uri">完整地址或相对于基地址的路径。</param>
    /// <param name="method">实际 HTTP 方法，例如 Method.Post、Method.Put 或 Method.Patch。</param>
    /// <param name="body">待序列化的数据，字符串也按 JSON 字符串处理。</param>
    /// <returns>已附加 JSON 请求体的独立请求。</returns>
    RestRequest CreateRequest<TBody>(string uri, Method method, TBody body);
}

/// <summary>基于 RestSharp Method 的异步请求入口。调用方可以直接指定 HTTP 方法。</summary>
public interface IHttpRequestAsyncBaseService : IHttpRequestBaseService {
    /// <summary>异步发送无请求体的请求并读取 JSON 响应。</summary>
    /// <typeparam name="TResult">反序列化后的响应类型。</typeparam>
    /// <param name="uri">完整地址或相对于基地址的路径。</param>
    /// <param name="method">请求方法，例如 Method.Get。</param>
    /// <param name="options">仅本次生效的认证、请求头和超时，省略时使用服务配置。</param>
    /// <param name="token">取消本次请求的令牌。</param>
    /// <returns>解析后的 JSON 结果，空响应抛出 InvalidDataException。</returns>
    Task<TResult> RequestAsync<TResult>(string uri, Method method, RestRequestOptions? options = null, CancellationToken token = default);

    /// <summary>异步发送 JSON 请求体并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">反序列化后的响应类型。</typeparam>
    /// <param name="uri">完整地址或相对于基地址的路径。</param>
    /// <param name="method">请求方法，例如 Method.Post 或 Method.Patch。</param>
    /// <param name="body">需要序列化为 JSON 的数据。</param>
    /// <param name="options">仅本次生效的认证、请求头和超时，省略时使用服务配置。</param>
    /// <param name="token">取消本次请求的令牌。</param>
    /// <returns>解析后的 JSON 结果，空响应抛出 InvalidDataException。</returns>
    Task<TResult> RequestAsync<TBody, TResult>(string uri, Method method, TBody body, RestRequestOptions? options = null, CancellationToken token = default);

    /// <summary>发送原始消息，保留 HTTP 方法和请求体，由调用方判断状态码。</summary>
    /// <param name="request">调用方创建的 RestRequest，已有请求头优先。服务会补充默认配置，每次发送请新建请求。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>RestSharp 原始响应，请检查 IsSuccessful、StatusCode 和 ErrorException。</returns>
    Task<RestResponse> SendRawAsync(RestRequest request, CancellationToken token = default);

    /// <summary>发送原始消息，保留 HTTP 方法和请求体，由调用方判断状态码。</summary>
    /// <param name="request">调用方创建的 RestRequest，已有请求头优先。服务会补充默认配置，每次发送请新建请求。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>RestSharp 原始响应，请检查 IsSuccessful、StatusCode 和 ErrorException。</returns>
    Task<RestResponse> SendRawAsync(RestRequest request, RestRequestOptions options, CancellationToken token = default);
}

/// <summary>基于 RestSharp Method 的同步请求入口。调用方可以直接指定 HTTP 方法。</summary>
public interface IHttpRequestSyncBaseService : IHttpRequestBaseService {
    /// <summary>同步发送无请求体的请求并读取 JSON 响应。</summary>
    /// <typeparam name="TResult">反序列化后的响应类型。</typeparam>
    /// <param name="uri">完整地址或相对于基地址的路径。</param>
    /// <param name="method">请求方法，例如 Method.Get。</param>
    /// <param name="options">仅本次生效的认证、请求头和超时，省略时使用服务配置。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>解析后的 JSON 结果，空响应抛出 InvalidDataException。</returns>
    TResult Request<TResult>(string uri, Method method, RestRequestOptions? options = null, CancellationToken token = default);

    /// <summary>同步发送 JSON 请求体并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">反序列化后的响应类型。</typeparam>
    /// <param name="uri">完整地址或相对于基地址的路径。</param>
    /// <param name="method">请求方法，例如 Method.Post 或 Method.Patch。</param>
    /// <param name="body">需要序列化为 JSON 的数据。</param>
    /// <param name="options">仅本次生效的认证、请求头和超时，省略时使用服务配置。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>解析后的 JSON 结果，空响应抛出 InvalidDataException。</returns>
    TResult Request<TBody, TResult>(string uri, Method method, TBody body, RestRequestOptions? options = null, CancellationToken token = default);

    /// <summary>发送原始消息，保留 HTTP 方法和请求体，由调用方判断状态码。</summary>
    /// <param name="request">调用方创建的 RestRequest，已有请求头优先。服务会补充默认配置，每次发送请新建请求。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>RestSharp 原始响应，请检查 IsSuccessful、StatusCode 和 ErrorException。</returns>
    RestResponse SendRaw(RestRequest request, CancellationToken token = default);

    /// <summary>发送原始消息，保留 HTTP 方法和请求体，由调用方判断状态码。</summary>
    /// <param name="request">调用方创建的 RestRequest，已有请求头优先。服务会补充默认配置，每次发送请新建请求。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>RestSharp 原始响应，请检查 IsSuccessful、StatusCode 和 ErrorException。</returns>
    RestResponse SendRaw(RestRequest request, RestRequestOptions options, CancellationToken token = default);
}
