using System.Net.Http.Json;

namespace SecondChapter.Admin.Services;

/// <summary>
/// Calls the API's admin endpoints over the internal Docker network (port 8081, never exposed by the
/// proxy) with the shared internal key. Configure AdminApi:BaseUrl and AdminApi:InternalKey.
/// </summary>
public sealed class AdminApiClient(HttpClient http, ILogger<AdminApiClient> logger)
{
    public async Task<ApiPing?> PingAsync(CancellationToken ct = default)
    {
        try
        {
            return await http.GetFromJsonAsync<ApiPing>("admin/v1/ping", ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Admin API ping failed");
            return null;
        }
    }
}

public sealed record ApiPing(string Status, string Service, string Version, string Environment, DateTimeOffset ServerTime);
