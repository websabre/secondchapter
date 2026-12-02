namespace SecondChapter.Application.Abstractions;

/// <summary>Verifies a captcha token from a public form (Cloudflare Turnstile in production).</summary>
public interface ICaptchaVerifier
{
    Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken cancellationToken = default);
}
