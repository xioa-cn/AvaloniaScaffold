using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using RestSharp;
using Scaffold.Common.Utils.HttpUtils;

// 从仓库根目录执行 dotnet publish Test/Scaffold.HttpUtils.AotSmoke -c Release -r win-x64
// 再运行 bin/Release/net10.0/win-x64/publish 下的原生程序。普通 dotnet run 不能验证 Native AOT。
if (RuntimeFeature.IsDynamicCodeSupported || JsonSerializer.IsReflectionEnabledByDefault)
    throw new InvalidOperationException("请运行 Native AOT 发布产物，并关闭 JSON 反射。");

static RestClientOptions Config() => new("https://example.invalid/") {
    ConfigureMessageHandler = _ => new TestHandler()
};

static void Check(bool condition, string step) {
    if (!condition) throw new InvalidOperationException(step);
    Console.WriteLine($"PASS {step}");
}

using IHttpRequestService sync = new HttpRequestService(Config(), OrderJson.Default);
using IHttpRequestAsyncService asyncService = new HttpRequestAsyncService(Config(), OrderJson.Default);
sync.SetBasicAuth("test", "test");
asyncService.SetBearerToken("default");
var body = new Order(42);
var once = new RestRequestOptions { BearerToken = "once" };
Check(sync.Get<Order>("orders") == body, "GET");
Check(sync.Request<Order, Order>("orders", Method.Put, body) == body, "PUT");
Check(await asyncService.PostAsync<Order, Order>("orders", body, once) == body, "POST");
Check(await asyncService.RequestAsync<Order, Order>("orders", Method.Patch, body) == body, "PATCH");
var raw = new RestRequest("orders", Method.Post).AddJsonBody(body);
Check((await asyncService.SendRawAsync(raw, once)).IsSuccessful, "RestSharp AddJsonBody");
await asyncService.DeleteAsync("orders");
Check((await asyncService.SendRawAsync(new RestRequest("missing"))).StatusCode == HttpStatusCode.NotFound,
    "DELETE and raw 404");

using var output = new MemoryStream();
sync.DownloadStream("sync-file", output);
await asyncService.DownloadStreamAsync("file", output);
Check(output.CanWrite && output.ToArray().AsSpan().SequenceEqual("abcabc"u8), "sync and async downloads");
try {
    await asyncService.GetAsync<Order>("orders", new CancellationToken(true));
    throw new InvalidOperationException("取消请求仍被发送。");
} catch (OperationCanceledException) {
    Console.WriteLine("PASS cancellation");
}

// 无上下文时允许非 JSON 操作。需要元数据的请求应在发送前失败。
using var plain = new HttpRequestService(Config());
Check(plain.GetString("plain") == "abc", "plain text without JSON context");
try {
    plain.Get<Order>("orders");
    throw new InvalidOperationException("缺少 JSON 上下文时未拒绝请求。");
} catch (NotSupportedException error) when (error.Message.Contains(nameof(Order))) {
    Console.WriteLine("PASS missing JSON context");
}
Console.WriteLine("PASS Native AOT, JSON reflection disabled");

// 只替换网络传输层，RestSharp 负责生成请求、认证和处理响应，不访问实际业务系统。
internal sealed class TestHandler : HttpMessageHandler {
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) {
        var method = request.Method.Method;
        var auth = request.Headers.Authorization?.ToString();
        var path = request.RequestUri!.AbsolutePath;
        var expected = (method, path) switch {
            ("GET", "/plain") => null,
            ("POST", _) => "Bearer once",
            ("PUT", _) or ("GET", "/sync-file" or "/orders") => "Basic dGVzdDp0ZXN0",
            _ => "Bearer default"
        };
        if (auth != expected) throw new InvalidOperationException("认证头不符合预期。");
        if (path == "/missing") return new(HttpStatusCode.NotFound);
        if (path is "/file" or "/sync-file" or "/plain") return new(HttpStatusCode.OK) { Content = new ByteArrayContent("abc"u8.ToArray()) };
        if (method == "DELETE") return new(HttpStatusCode.NoContent);
        const string json = """{"orderId":42}""";
        if (method is "POST" or "PUT" or "PATCH" && await request.Content!.ReadAsStringAsync(token) != json)
            throw new InvalidOperationException("请求体没有按源生成上下文序列化。");
        return new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}

internal sealed record Order(int OrderId);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Order))]
internal partial class OrderJson : JsonSerializerContext { }
