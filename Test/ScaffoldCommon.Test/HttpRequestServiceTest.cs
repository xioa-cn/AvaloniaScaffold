using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using RestSharp;
using Scaffold.Common.Utils.HttpUtils;

namespace ScaffoldCommon.Test;

public sealed class HttpRequestServiceTest {
    // 用内存中的处理器接收 RestSharp 实际构造的请求，不依赖外部服务器。
    private sealed class Stub(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler {
        public int DisposeCount { get; private set; }

        protected override void Dispose(bool disposing) {
            if (disposing) DisposeCount++;
            base.Dispose(disposing);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            send(request, token);
    }

    private static RestClientOptions Options(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) =>
        new("https://example.invalid/api/") { ConfigureMessageHandler = _ => new Stub(send) };

    private static HttpResponseMessage Reply(string text, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(text, Encoding.UTF8, "application/json") };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DisposeReleasesRestSharpOnceAndPreventsReuse(bool useAsync) {
        var handler = new Stub((_, _) => Task.FromResult(Reply("ok")));
        var config = new RestClientOptions("https://example.invalid/") { ConfigureMessageHandler = _ => handler };
        IHttpRequestBaseService service = useAsync ? new HttpRequestAsyncService(config) : new HttpRequestService(config);
        service.SetBearerToken("test");
        service.Dispose();
        service.Dispose();
        Assert.Equal(1, handler.DisposeCount);
        Assert.Throws<ObjectDisposedException>(() => service.SetBearerToken("other"));
        if (service is IHttpRequestAsyncService asyncService)
            await Assert.ThrowsAsync<ObjectDisposedException>(() => asyncService.GetStringAsync("status"));
        else
            Assert.Throws<ObjectDisposedException>(() => ((IHttpRequestService)service).GetString("status"));
    }

    [Fact]
    public async Task TimeoutOnlyAppliesToOneRequest() {
        using var service = new HttpRequestAsyncService(Options(async (request, token) => {
            if (request.RequestUri!.AbsolutePath.EndsWith("/slow", StringComparison.Ordinal))
                await Task.Delay(TimeSpan.FromSeconds(5), token);
            return Reply("ok");
        }));
        var options = new RestRequestOptions { Timeout = TimeSpan.FromMilliseconds(100) };
        await Assert.ThrowsAsync<TimeoutException>(() => service.GetStringAsync("slow", options));
        Assert.Equal("ok", await service.GetStringAsync("status"));
    }

    [Fact]
    public async Task JsonRequestsUseCorrectMethodAndSourceGeneratedMetadata() {
        var calls = new List<string>();
        using IHttpRequestAsyncService service = new HttpRequestAsyncService(Options(async (request, token) => {
            calls.Add(request.Method.Method);
            Assert.Equal("/api/orders", request.RequestUri!.AbsolutePath);
            if (request.Content != null) {
                Assert.Equal("application/json", request.Content.Headers.ContentType!.MediaType);
                Assert.Equal("""{"id":1}""", await request.Content.ReadAsStringAsync(token));
            }
            return Reply("""{"id":2}""");
        }), HttpTestJsonContext.Default);
        var body = new HttpTestOrder(1);
        Assert.Equal(2, (await service.GetAsync<HttpTestOrder>("orders")).Id);
        Assert.Equal(2, (await service.PostAsync<HttpTestOrder, HttpTestOrder>("orders", body)).Id);
        Assert.Equal(2, (await service.PutAsync<HttpTestOrder, HttpTestOrder>("orders", body)).Id);
        Assert.Equal(2, (await service.PatchAsync<HttpTestOrder, HttpTestOrder>("orders", body)).Id);
        Assert.Equal(2, (await service.DeleteAsync<HttpTestOrder>("orders")).Id);
        Assert.Equal(["GET", "POST", "PUT", "PATCH", "DELETE"], calls);
    }

    [Fact]
    public async Task PerRequestCredentialsAndHeadersDoNotChangeDefaults() {
        using var service = new HttpRequestAsyncService(Options((request, _) => {
            var station = request.Headers.TryGetValues("X-Station", out var values) ? values.Single() : "-";
            return Task.FromResult(Reply($"{request.Headers.Authorization}|{station}"));
        }));
        service.SetDefaultHeader("X-Station", "A");
        service.SetBasicAuth("test", "test");
        Assert.Equal("Basic dGVzdDp0ZXN0|A", await service.GetStringAsync("status"));
        service.SetBearerToken("default");
        var options = new RestRequestOptions {
            BearerToken = "once", Headers = new Dictionary<string, string> { ["x-station"] = "B" }
        };
        Assert.Equal("Bearer once|B", await service.GetStringAsync("status", options));
        Assert.Equal("Bearer default|A", await service.GetStringAsync("status"));
        var raw = new RestRequest("status").AddHeader("Authorization", "Bearer explicit");
        Assert.Equal("Bearer explicit|B", (await service.SendRawAsync(raw, options)).Content);
        service.ClearAuth();
        Assert.Equal("|A", await service.GetStringAsync("status"));
        service.RemoveDefaultHeader("x-station");
        Assert.Equal("|-", await service.GetStringAsync("status"));
    }

    [Fact]
    public async Task CancellationReachesRestSharpAndPreventsFurtherRequests() {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var count = 0;
        using var service = new HttpRequestAsyncService(Options(async (_, token) => {
            count++;
            started.TrySetResult();
            await Task.Delay(TimeSpan.FromSeconds(10), token);
            return Reply("1");
        }));
        using var source = new CancellationTokenSource();
        var running = service.GetAsync<int>("slow", source.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.DeleteAsync("order", source.Token));
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task RawPreservesHttpErrorsAndDownloadsNeverWriteErrorPages() {
        using var service = new HttpRequestAsyncService(Options((_, _) =>
            Task.FromResult(Reply("missing", HttpStatusCode.NotFound))));
        var raw = await service.SendRawAsync(new RestRequest("missing"));
        Assert.Equal(HttpStatusCode.NotFound, raw.StatusCode);
        Assert.Equal("missing", raw.Content);
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => service.GetStringAsync("missing"));
        Assert.Equal(HttpStatusCode.NotFound, error.StatusCode);
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<HttpRequestException>(() => service.DownloadStreamAsync("missing", output));
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task BaseRequestsUseTheSuppliedMethodAndKeepIndependentSettings() {
        static Task<HttpResponseMessage> Echo(HttpRequestMessage request, CancellationToken _) =>
            Task.FromResult(Reply(JsonSerializer.Serialize($"{request.Method}:{request.Headers.Authorization}")));

        using IHttpRequestAsyncBaseService asyncService = new HttpRequestAsyncService(Options(Echo));
        using IHttpRequestSyncBaseService syncService = new HttpRequestService(Options(Echo));
        asyncService.SetBearerToken("async");
        syncService.SetBearerToken("sync");
        Assert.Equal("DELETE:Bearer sync", syncService.Request<string>("orders", Method.Delete));
        Assert.Equal("GET:Bearer async", await asyncService.RequestAsync<string>("orders", Method.Get));
        var body = new HttpTestOrder(7);
        Assert.Equal("PATCH:Bearer async", await asyncService.RequestAsync<HttpTestOrder, string>("orders", Method.Patch, body));
        Assert.Equal("PUT:Bearer sync", syncService.Request<HttpTestOrder, string>("orders", Method.Put, body));
    }

    [Fact]
    public void SynchronousRequestsUseJsonMetadataAndRespectCancellationBeforeSending() {
        var calls = new List<string>();
        using IHttpRequestService service = new HttpRequestService(Options((request, _) => {
            calls.Add(request.Method.Method);
            return Task.FromResult(Reply("""{"id":2}"""));
        }), HttpTestJsonContext.Default);
        var body = new HttpTestOrder(1);
        Assert.Equal(2, service.Get<HttpTestOrder>("orders").Id);
        Assert.Equal(2, service.Post<HttpTestOrder, HttpTestOrder>("orders", body).Id);
        Assert.Equal(2, service.Put<HttpTestOrder, HttpTestOrder>("orders", body).Id);
        Assert.Equal(2, service.Patch<HttpTestOrder, HttpTestOrder>("orders", body).Id);
        Assert.Equal(2, service.Delete<HttpTestOrder>("orders").Id);
        Assert.ThrowsAny<OperationCanceledException>(() => service.Delete("orders", new CancellationToken(true)));
        Assert.Equal(["GET", "POST", "PUT", "PATCH", "DELETE"], calls);
    }

    [Fact]
    public void SynchronousErrorsPreserveTheRawResponseAndStatusCode() {
        using var service = new HttpRequestService(Options((_, _) =>
            Task.FromResult(Reply("missing", HttpStatusCode.NotFound))));
        var request = service.CreateRequest("missing", Method.Get);
        Assert.Equal("missing", service.SendRaw(request).Content);
        var error = Assert.Throws<HttpRequestException>(() => service.GetString("missing"));
        Assert.Equal(HttpStatusCode.NotFound, error.StatusCode);
    }

    private sealed class SyncOnlyStream : MemoryStream {
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("同步下载不能调用 WriteAsync。");

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("同步下载不能调用 WriteAsync。");
    }

    [Fact]
    public void SynchronousMethodsSupportEmptyResponsesAndBinaryData() {
        byte[] bytes = [0, 1, 128, 255];
        using IHttpRequestService service = new HttpRequestService(Options((request, _) => Task.FromResult(
            request.Method == HttpMethod.Get
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                : new HttpResponseMessage(HttpStatusCode.NoContent))));
        service.Post("orders", new HttpTestOrder(1));
        service.Delete("orders");
        Assert.Throws<InvalidDataException>(() => service.Delete<HttpTestOrder>("orders"));
        Assert.Equal(bytes, service.GetBytes("data"));
        using var output = new SyncOnlyStream();
        service.DownloadStream("data", output);
        Assert.True(output.CanWrite);
        Assert.Equal(bytes, output.ToArray());
    }
}

internal sealed record HttpTestOrder(int Id);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(HttpTestOrder))]
internal partial class HttpTestJsonContext : JsonSerializerContext { }
