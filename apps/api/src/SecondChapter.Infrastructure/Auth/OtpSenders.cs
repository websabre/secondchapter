using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Common;

namespace SecondChapter.Infrastructure.Auth;

/// <summary>
/// Development and tests only: keeps the last code per phone in memory instead of sending it.
/// Refused in Production at startup (see AuthServices).
/// </summary>
public sealed class FakeOtpInbox
{
    private readonly ConcurrentDictionary<string, (string Code, OtpChannel Channel)> _last = new();

    public void Put(PhoneNumber phone, string code, OtpChannel channel) => _last[phone.E164] = (code, channel);

    public (string Code, OtpChannel Channel)? Latest(PhoneNumber phone) =>
        _last.TryGetValue(phone.E164, out var v) ? v : null;

    /// <summary>Simulates a provider outage for a channel (tests of the fallback path).</summary>
    public ConcurrentDictionary<OtpChannel, bool> Failing { get; } = new();
}

public sealed class FakeOtpSender(OtpChannel channel, FakeOtpInbox inbox) : IOtpSender
{
    public OtpChannel Channel => channel;

    public Task<bool> SendAsync(PhoneNumber phone, string code, string language, CancellationToken cancellationToken = default)
    {
        if (inbox.Failing.TryGetValue(channel, out var failing) && failing)
        {
            return Task.FromResult(false);
        }

        inbox.Put(phone, code, channel);
        return Task.FromResult(true);
    }
}

public sealed class WhatsAppOptions
{
    public const string SectionName = "WhatsApp";

    /// <summary>Graph API version, e.g. "v21.0". TODO(owner): pin to the version current at go-live.</summary>
    public string ApiVersion { get; set; } = string.Empty;

    /// <summary>WhatsApp Business phone number id (Meta Business Manager).</summary>
    public string PhoneNumberId { get; set; } = string.Empty;

    /// <summary>System-user access token. Secret.</summary>
    public string AccessToken { get; set; } = string.Empty;

    /// <summary>Approved authentication template name (category AUTHENTICATION, with a copy-code button).</summary>
    public string TemplateName { get; set; } = string.Empty;

    public bool IsConfigured =>
        ApiVersion.Length > 0 && PhoneNumberId.Length > 0 && AccessToken.Length > 0 && TemplateName.Length > 0;
}

/// <summary>
/// WhatsApp Cloud API (Meta) sender using an approved authentication template. Requires Meta business
/// verification and an approved template in English and Telugu (open question). Never logs phone or code.
/// </summary>
internal sealed class WhatsAppCloudOtpSender(HttpClient http, IOptions<WhatsAppOptions> options, ILogger<WhatsAppCloudOtpSender> logger)
    : IOtpSender
{
    public OtpChannel Channel => OtpChannel.WhatsApp;

    public async Task<bool> SendAsync(PhoneNumber phone, string code, string language, CancellationToken cancellationToken = default)
    {
        var o = options.Value;
        var body = new
        {
            messaging_product = "whatsapp",
            to = phone.E164.TrimStart('+'),
            type = "template",
            template = new
            {
                name = o.TemplateName,
                language = new { code = language == "te" ? "te" : "en" },
                components = new object[]
                {
                    new { type = "body", parameters = new[] { new { type = "text", text = code } } },
                    new { type = "button", sub_type = "url", index = "0", parameters = new[] { new { type = "text", text = code } } },
                },
            },
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{o.ApiVersion}/{o.PhoneNumberId}/messages")
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", o.AccessToken);

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("WhatsApp OTP rejected with HTTP {Status}", (int)response.StatusCode);
            }

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "WhatsApp OTP send failed");
            return false;
        }
    }
}

// TODO(owner): SMS fallback provider (DLT-registered sender id and template) is not chosen yet
// (docs/open-questions.md). Add an IOtpSender with Channel = Sms here; until then the API offers the
// SMS fallback only when the fake sender is enabled (development and tests).

public sealed class AttestationOptions
{
    public const string SectionName = "Attestation";

    /// <summary>"off" (development/tests only), "fake" (accepts the token "fake-ok"; staging until Play
    /// Integrity is set up) or "play-integrity" (production). Production refuses anything else.</summary>
    public string Mode { get; set; } = "off";
}

internal sealed class ConfiguredAttestationVerifier(IOptions<AttestationOptions> options, ILogger<ConfiguredAttestationVerifier> logger)
    : IAppAttestationVerifier
{
    public Task<bool> VerifyAsync(string? token, CancellationToken cancellationToken = default)
    {
        switch (options.Value.Mode)
        {
            case "off":
                return Task.FromResult(true);
            case "fake":
                return Task.FromResult(token == "fake-ok");
            default:
                // TODO(owner): Google Play Integrity (decodeIntegrityToken with a service account from a Google
                // Cloud project linked to the Play Console listing). Fails closed until implemented.
                logger.LogError("Play Integrity verification is not implemented; refusing OTP send");
                return Task.FromResult(false);
        }
    }
}
