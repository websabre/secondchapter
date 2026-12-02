using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Domain.Common;
using SecondChapter.Infrastructure.Auth;

namespace SecondChapter.Api.Tests.Auth;

/// <summary>Plays the app: asks for a code, reads it from the fake inbox, signs in, onboards.</summary>
public sealed class AuthTestClient(WebApplicationFactory<Program> factory)
{
    private static int _seq;

    public HttpClient Http { get; } = factory.CreateClient();
    public string DeviceId { get; set; } = Guid.NewGuid().ToString();
    public string Phone { get; set; } = NewPhone();
    public string? AccessToken { get; private set; }
    public string? RefreshToken { get; private set; }
    public Guid MemberId { get; private set; }

    public static string NewPhone() => "7" + (Interlocked.Increment(ref _seq) + Random.Shared.Next(100_000_000, 900_000_000)).ToString("D9");

    public Task<HttpResponseMessage> RequestCodeAsync(string channel = "whatsapp", string attestation = "fake-ok", string? phone = null) =>
        Http.PostAsJsonAsync("/v1/auth/otp/request", new { phone = phone ?? Phone, channel, deviceId = DeviceId, attestationToken = attestation, language = "te" });

    public string LatestCode()
    {
        PhoneNumber.TryParse(Phone, out var p);
        return factory.Services.GetRequiredService<FakeOtpInbox>().Latest(p)?.Code ?? throw new InvalidOperationException("no code sent");
    }

    public Task<HttpResponseMessage> VerifyAsync(string code, string? deviceId = null) =>
        Http.PostAsJsonAsync("/v1/auth/otp/verify", new { phone = Phone, code, deviceId = deviceId ?? DeviceId, language = "te" });

    public async Task<JsonElement> SignInAsync()
    {
        (await RequestCodeAsync()).EnsureSuccessStatusCode();
        var response = await VerifyAsync(LatestCode());
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        UseTokens(body.GetProperty("tokens"));
        MemberId = body.GetProperty("memberId").GetGuid();
        return body;
    }

    public void UseTokens(JsonElement tokens)
    {
        AccessToken = tokens.GetProperty("accessToken").GetString();
        RefreshToken = tokens.GetProperty("refreshToken").GetString();
        Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AccessToken);
    }

    public Task<HttpResponseMessage> RefreshAsync(string? token = null, string? deviceId = null) =>
        Http.PostAsJsonAsync("/v1/auth/refresh", new { refreshToken = token ?? RefreshToken, deviceId = deviceId ?? DeviceId });

    public Task<HttpResponseMessage> ConsentAsync(int version = 1) =>
        Http.PostAsJsonAsync("/v1/me/consents", new { purpose = "account", version, language = "te" });

    public Task<HttpResponseMessage> IdentityAsync(string dob, string name = "Ravi Kumar", string gender = "man") =>
        Http.PutAsJsonAsync("/v1/me/identity", new { name, gender, dateOfBirth = dob });

    /// <summary>Signed in, consented and identity set (an onboarded adult).</summary>
    public async Task OnboardAsync()
    {
        await SignInAsync();
        (await ConsentAsync()).EnsureSuccessStatusCode();
        (await IdentityAsync("1980-05-20")).EnsureSuccessStatusCode();
    }

    public static async Task<string?> CodeOf(HttpResponseMessage r) =>
        (await Json(r)).TryGetProperty("code", out var c) ? c.GetString() : null;

    /// <summary>Reads the body once and caches it, so a test can look at the code and other fields.</summary>
    public static async Task<JsonElement> Json(HttpResponseMessage r)
    {
        await r.Content.LoadIntoBufferAsync();
        return JsonSerializer.Deserialize<JsonElement>(await r.Content.ReadAsStringAsync());
    }
}
