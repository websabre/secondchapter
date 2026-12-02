using System.Net;
using System.Net.Http.Json;

namespace SecondChapter.Admin.Services;

/// <summary>
/// Calls the API's admin endpoints over the internal Docker network (port 8081, never exposed by the
/// proxy) with the shared internal key and the acting staff member (see StaffHeadersHandler).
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

    public Task<ApiResult<PagedList<WaitlistItem>>> GetWaitlistAsync(int page, int pageSize, CancellationToken ct = default) =>
        GetJsonAsync<PagedList<WaitlistItem>>($"admin/v1/waitlist?page={page}&pageSize={pageSize}", ct);

    /// <summary>Staging only: the fake OTP sender's last code for a phone. Null if none or not available.</summary>
    public async Task<TestOtp?> GetTestOtpAsync(string phone, CancellationToken ct = default)
    {
        var result = await GetJsonAsync<TestOtp>($"admin/v1/test-otp?phone={Uri.EscapeDataString(phone)}", ct);
        return result.Value;
    }

    /// <summary>Streams the CSV straight through; the caller disposes the response.</summary>
    public Task<HttpResponseMessage> ExportWaitlistAsync(CancellationToken ct = default) =>
        http.GetAsync("admin/v1/waitlist/export", HttpCompletionOption.ResponseHeadersRead, ct);

    internal async Task<ApiResult<T>> GetJsonAsync<T>(string url, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(url, ct);
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                return ApiResult<T>.Forbidden();
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return ApiResult<T>.Unavailable();
            }

            response.EnsureSuccessStatusCode();
            return ApiResult<T>.Ok((await response.Content.ReadFromJsonAsync<T>(ct))!);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Admin API call failed: {Url}", url.Split('?')[0]);
            return ApiResult<T>.Unavailable();
        }
    }
}

public sealed record ApiResult<T>(T? Value, bool IsForbidden, bool IsUnavailable)
{
    public static ApiResult<T> Ok(T value) => new(value, false, false);
    public static ApiResult<T> Forbidden() => new(default, true, false);
    public static ApiResult<T> Unavailable() => new(default, false, true);
}

public sealed record ApiPing(string Status, string Service, string Version, string Environment, DateTimeOffset ServerTime);

public sealed record PagedList<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total)
{
    public int PageCount => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
}

public sealed record WaitlistItem(
    Guid Id, string Name, string Phone, string City, string Language, int ConsentVersion, string ConsentText, DateTimeOffset CreatedAt);

public sealed record TestOtp(string Code, string Channel);
