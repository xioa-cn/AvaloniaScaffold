using RestSharp;

namespace Scaffold.Common.Utils.HttpUtils;

/// <summary>异步 HTTP 请求，适用于界面和后台任务。</summary>
/// <remarks>
/// 除原始发送外，非 2xx 响应抛出 HttpRequestException，可通过 StatusCode 获取状态码。
/// 应复用服务实例，在全部请求完成后释放。Native AOT 需要为请求体和响应类型提供源生成的 JSON 元数据。
/// </remarks>
public interface IHttpRequestAsyncService : IHttpRequestAsyncBaseService {
    /// <summary>发送 GET，读取 JSON 响应。</summary>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    Task<TResult> GetAsync<TResult>(string uri, CancellationToken token = default);

    /// <summary>发送 GET，读取 JSON 响应。</summary>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    Task<TResult> GetAsync<TResult>(string uri, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 POST，提交 JSON 并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    Task<TResult> PostAsync<TBody, TResult>(string uri, TBody body, CancellationToken token = default);

    /// <summary>发送 POST，提交 JSON 并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    Task<TResult> PostAsync<TBody, TResult>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 POST 并提交 JSON，只检查状态码，适用于无响应体的接口。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>请求成功后完成的任务。</returns>
    Task PostAsync<TBody>(string uri, TBody body, CancellationToken token = default);

    /// <summary>发送 POST 并提交 JSON，只检查状态码，适用于无响应体的接口。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>请求成功后完成的任务。</returns>
    Task PostAsync<TBody>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 PUT，替换资源并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    Task<TResult> PutAsync<TBody, TResult>(string uri, TBody body, CancellationToken token = default);

    /// <summary>发送 PUT，替换资源并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    Task<TResult> PutAsync<TBody, TResult>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 PATCH，局部更新资源并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    Task<TResult> PatchAsync<TBody, TResult>(string uri, TBody body, CancellationToken token = default);

    /// <summary>发送 PATCH，局部更新资源并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    Task<TResult> PatchAsync<TBody, TResult>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 DELETE，读取 JSON 响应。</summary>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    Task<TResult> DeleteAsync<TResult>(string uri, CancellationToken token = default);

    /// <summary>发送 DELETE，读取 JSON 响应。</summary>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    Task<TResult> DeleteAsync<TResult>(string uri, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 DELETE，只检查状态码，适用于无响应体的接口。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>请求成功后完成的任务。</returns>
    Task DeleteAsync(string uri, CancellationToken token = default);

    /// <summary>发送 DELETE，只检查状态码，适用于无响应体的接口。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>请求成功后完成的任务。</returns>
    Task DeleteAsync(string uri, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 GET，按响应编码读取文本，不做 JSON 解析。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>完整响应文本，空响应返回空字符串。</returns>
    Task<string> GetStringAsync(string uri, CancellationToken token = default);

    /// <summary>发送 GET，按响应编码读取文本，不做 JSON 解析。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>完整响应文本，空响应返回空字符串。</returns>
    Task<string> GetStringAsync(string uri, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 GET，将响应读入内存。大文件请使用流式下载。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>完整响应字节，空响应返回空数组。</returns>
    Task<byte[]> GetBytesAsync(string uri, CancellationToken token = default);

    /// <summary>发送 GET，将响应读入内存。大文件请使用流式下载。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>完整响应字节，空响应返回空数组。</returns>
    Task<byte[]> GetBytesAsync(string uri, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 GET，成功后直接写入目标流。传输中断时可能留下部分数据。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="destination">从当前位置开始写入的可写流，由调用方负责释放，方法不会重置位置。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>写入完成时结束的任务。</returns>
    Task DownloadStreamAsync(string uri, Stream destination, CancellationToken token = default);

    /// <summary>发送 GET，成功后直接写入目标流。传输中断时可能留下部分数据。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="destination">从当前位置开始写入的可写流，由调用方负责释放，方法不会重置位置。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">取消本次请求的令牌，可省略。取消时抛出 OperationCanceledException。</param>
    /// <returns>写入完成时结束的任务。</returns>
    Task DownloadStreamAsync(string uri, Stream destination, RestRequestOptions options, CancellationToken token = default);
}

/// <summary>同步 HTTP 请求，会阻塞当前线程。Avalonia 界面请使用异步服务。</summary>
/// <remarks>
/// 除原始发送外，非 2xx 响应抛出 HttpRequestException，可通过 StatusCode 获取状态码。
/// 应复用服务实例，在全部请求完成后释放。Native AOT 需要为请求体和响应类型提供源生成的 JSON 元数据。
/// </remarks>
public interface IHttpRequestService : IHttpRequestSyncBaseService {
    /// <summary>发送 GET，读取 JSON 响应。</summary>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    TResult Get<TResult>(string uri, CancellationToken token = default);

    /// <summary>发送 GET，读取 JSON 响应。</summary>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    TResult Get<TResult>(string uri, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 POST，提交 JSON 并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    TResult Post<TBody, TResult>(string uri, TBody body, CancellationToken token = default);

    /// <summary>发送 POST，提交 JSON 并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    TResult Post<TBody, TResult>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 POST 并提交 JSON，只检查状态码，适用于无响应体的接口。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    void Post<TBody>(string uri, TBody body, CancellationToken token = default);

    /// <summary>发送 POST 并提交 JSON，只检查状态码，适用于无响应体的接口。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    void Post<TBody>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 PUT，替换资源并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    TResult Put<TBody, TResult>(string uri, TBody body, CancellationToken token = default);

    /// <summary>发送 PUT，替换资源并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    TResult Put<TBody, TResult>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 PATCH，局部更新资源并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    TResult Patch<TBody, TResult>(string uri, TBody body, CancellationToken token = default);

    /// <summary>发送 PATCH，局部更新资源并读取 JSON 响应。</summary>
    /// <typeparam name="TBody">请求体类型。</typeparam>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="body">按 JSON 序列化的请求体，字符串也按 JSON 字符串处理。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    TResult Patch<TBody, TResult>(string uri, TBody body, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 DELETE，读取 JSON 响应。</summary>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    TResult Delete<TResult>(string uri, CancellationToken token = default);

    /// <summary>发送 DELETE，读取 JSON 响应。</summary>
    /// <typeparam name="TResult">期望的 JSON 响应类型。</typeparam>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>反序列化后的结果。空响应或 JSON null 会抛出 InvalidDataException。</returns>
    TResult Delete<TResult>(string uri, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 DELETE，只检查状态码，适用于无响应体的接口。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    void Delete(string uri, CancellationToken token = default);

    /// <summary>发送 DELETE，只检查状态码，适用于无响应体的接口。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    void Delete(string uri, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 GET，按响应编码读取文本，不做 JSON 解析。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>完整响应文本，空响应返回空字符串。</returns>
    string GetString(string uri, CancellationToken token = default);

    /// <summary>发送 GET，按响应编码读取文本，不做 JSON 解析。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>完整响应文本，空响应返回空字符串。</returns>
    string GetString(string uri, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 GET，将响应读入内存。大文件请使用流式下载。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>完整响应字节，空响应返回空数组。</returns>
    byte[] GetBytes(string uri, CancellationToken token = default);

    /// <summary>发送 GET，将响应读入内存。大文件请使用流式下载。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">发送前检查取消。RestSharp 的同步 Execute 在发送中只能通过超时限制等待时间。</param>
    /// <returns>完整响应字节，空响应返回空数组。</returns>
    byte[] GetBytes(string uri, RestRequestOptions options, CancellationToken token = default);

    /// <summary>发送 GET，成功后直接写入目标流。传输中断时可能留下部分数据。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="destination">从当前位置开始写入的可写流，由调用方负责释放，方法不会重置位置。</param>
    /// <param name="token">传递给同步下载，在复制每块数据前也会检查取消。</param>
    void DownloadStream(string uri, Stream destination, CancellationToken token = default);

    /// <summary>发送 GET，成功后直接写入目标流。传输中断时可能留下部分数据。</summary>
    /// <param name="uri">完整 HTTP(S) 地址，或相对于服务基地址的路径。</param>
    /// <param name="destination">从当前位置开始写入的可写流，由调用方负责释放，方法不会重置位置。</param>
    /// <param name="options">仅对本次请求生效的请求头、Bearer 令牌和超时。</param>
    /// <param name="token">传递给同步下载，在复制每块数据前也会检查取消。</param>
    void DownloadStream(string uri, Stream destination, RestRequestOptions options, CancellationToken token = default);
}
