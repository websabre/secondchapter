using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace SecondChapter.Admin.Tests;

/// <summary>Fake for the API's internal admin endpoints. Routes are matched by "METHOD path".</summary>
public sealed class FakeAdminApi : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, Func<HttpRequestMessage, HttpResponseMessage>> _routes = new();

    public ConcurrentQueue<RecordedRequest> Requests { get; } = new();

    public FakeAdminApi()
    {
        Json("GET admin/v1/ping", new { status = "ok", service = "second-chapter-api", version = "fake", environment = "testing", serverTime = DateTimeOffset.UtcNow });
    }

    public void Json(string route, object body, HttpStatusCode status = HttpStatusCode.OK) =>
        _routes[route] = _ => new HttpResponseMessage(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(body, JsonSerializerOptions.Web), Encoding.UTF8, "application/json"),
        };

    public void Raw(string route, Func<HttpRequestMessage, HttpResponseMessage> respond) => _routes[route] = respond;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimStart('/').TrimEnd('/');
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Enqueue(new RecordedRequest(request.Method.Method, path, request.RequestUri.Query,
            request.Headers.TryGetValues("X-Staff-Id", out var id) ? id.Single() : null,
            request.Headers.TryGetValues("X-Staff-Ip", out var ip) ? ip.Single() : null, body));

        return _routes.TryGetValue($"{request.Method.Method} {path}", out var respond)
            ? respond(request)
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}

public sealed record RecordedRequest(string Method, string Path, string Query, string? StaffId, string? StaffIp, string? Body);
