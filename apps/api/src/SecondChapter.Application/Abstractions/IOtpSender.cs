using SecondChapter.Domain.Common;

namespace SecondChapter.Application.Abstractions;

public enum OtpChannel
{
    WhatsApp = 1,
    Sms = 2,
}

/// <summary>
/// Delivers a one-time code. WhatsApp first, SMS as the fallback. Implementations must never log the
/// phone number or the code.
/// </summary>
public interface IOtpSender
{
    OtpChannel Channel { get; }

    /// <returns>True when the provider accepted the message.</returns>
    Task<bool> SendAsync(PhoneNumber phone, string code, string language, CancellationToken cancellationToken = default);
}

/// <summary>Verifies that a request comes from our genuine Android app (Play Integrity in production).</summary>
public interface IAppAttestationVerifier
{
    Task<bool> VerifyAsync(string? token, CancellationToken cancellationToken = default);
}
