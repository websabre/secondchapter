using System.Text.RegularExpressions;

namespace SecondChapter.ServiceDefaults.Observability;

/// <summary>
/// Removes phone numbers, tokens, secrets and email addresses from free text before it leaves the
/// process (Sentry events, breadcrumbs). This is a safety net, not a licence to log personal data:
/// code must still avoid logging phones, document content and chat text in the first place.
/// </summary>
public static partial class PiiScrubber
{
    public const string PhoneMask = "[phone]";
    public const string TokenMask = "[token]";
    public const string EmailMask = "[email]";
    public const string Redacted = "[redacted]";

    // key=value pairs whose value is a secret, e.g. in query strings or log text.
    [GeneratedRegex(@"(?i)\b(access_token|refresh_token|id_token|token|otp|code|password|passwd|secret|api_?key|key|dsn|signature)(\s*[=:]\s*)(""[^""]*""|[^&\s,;""]+)")]
    private static partial Regex SecretPair();

    [GeneratedRegex(@"(?i)\bbearer\s+[A-Za-z0-9._~+/=-]+")]
    private static partial Regex BearerToken();

    // JSON Web Tokens: three base64url segments, the first always starts with eyJ.
    [GeneratedRegex(@"\beyJ[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]*")]
    private static partial Regex Jwt();

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")]
    private static partial Regex Email();

    // International numbers in E.164-ish form: +CC followed by 8-14 digits, optional single separators.
    [GeneratedRegex(@"\+\d(?:[\s-]?\d){7,13}(?!\d)")]
    private static partial Regex InternationalPhone();

    // Indian mobile numbers: optional 91/0 prefix, then 10 digits starting 6-9, with optional separators.
    [GeneratedRegex(@"(?<!\d)(?:91[\s-]?|0)?[6-9]\d{4}[\s-]?\d{5}(?!\d)")]
    private static partial Regex IndianMobile();

    public static string? Scrub(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var s = Jwt().Replace(text, TokenMask);
        s = BearerToken().Replace(s, "Bearer " + TokenMask);
        s = SecretPair().Replace(s, m => m.Groups[1].Value + m.Groups[2].Value + Redacted);
        s = Email().Replace(s, EmailMask);
        s = InternationalPhone().Replace(s, PhoneMask);
        s = IndianMobile().Replace(s, PhoneMask);
        return s;
    }
}
