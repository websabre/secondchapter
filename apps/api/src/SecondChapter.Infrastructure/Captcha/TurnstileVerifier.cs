using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SecondChapter.Application.Abstractions;

namespace SecondChapter.Infrastructure.Captcha;

public sealed class TurnstileOptions
{
    public const string SectionName = "Turnstile";

    /// <summary>
    /// Secret key from the Cloudflare dashboard. For local development use Cloudflare's documented test
    /// secret 1x0000000000000000000000000000000AA (always passes) or 2x0000000000000000000000000000000AA
    /// (always fails). Empty = every token is refused (fail closed).
    /// </summary>
    public string SecretKey { get; set; } = string.Empty;
}

/// <summary>Server-side check of a Turnstile token (https://challenges.cloudflare.com/turnstile/v0/siteverify).</summary>
internal sealed class TurnstileVerifier(HttpClient http, IOptions<TurnstileOptions> options, ILogger<TurnstileVerifier> logger)
    : ICaptchaVerifier
{
    public async Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken cancellationToken = default)
    {
        var secret = options.Value.SecretKey;
        if (string.IsNullOrEmpty(secret) || string.IsNullOrWhiteSpace(token) || token.Length > 2048)
        {
            return false;
        }

        var form = new Dictionary<string, string> { ["secret"] = secret, ["response"] = token };
        if (!string.IsNullOrEmpty(remoteIp))
        {
            form["remoteip"] = remoteIp;
        }

        try
        {
            using var response = await http.PostAsync("turnstile/v0/siteverify", new FormUrlEncodedContent(form), cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<SiteVerifyResponse>(cancellationToken);
            if (result?.Success != true)
            {
                logger.LogInformation("Captcha refused: {Codes}", string.Join(",", result?.ErrorCodes ?? []));
            }

            return result?.Success == true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            logger.LogWarning(ex, "Captcha verification unavailable");
            return false;
        }
    }

    private sealed record SiteVerifyResponse(
        [property: JsonPropertyName("success")] bool Success,
        [property: JsonPropertyName("error-codes")] string[]? ErrorCodes);
}
