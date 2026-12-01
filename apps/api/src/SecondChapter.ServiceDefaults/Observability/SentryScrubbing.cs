using Sentry;

namespace SecondChapter.ServiceDefaults.Observability;

/// <summary>
/// Applied to every Sentry event and breadcrumb before it is sent. Drops request bodies, cookies,
/// query strings, user data and sensitive headers; scrubs free text with <see cref="PiiScrubber"/>.
/// </summary>
public static class SentryScrubbing
{
    private static readonly HashSet<string> SensitiveHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Authorization", "Cookie", "Set-Cookie", "X-Internal-Key", "X-Forwarded-For", "X-Real-IP",
        "CF-Connecting-IP", "True-Client-IP",
    };

    public static SentryEvent? ScrubEvent(SentryEvent evt)
    {
        // Never send request bodies (OTP codes, profile data, chat text, documents) or caller identity.
        evt.Request.Data = null;
        evt.Request.QueryString = null;
        evt.Request.Cookies = null;
        evt.Request.Url = PiiScrubber.Scrub(evt.Request.Url);
        foreach (var header in evt.Request.Headers.Keys.Where(SensitiveHeaders.Contains).ToList())
        {
            evt.Request.Headers.Remove(header);
        }

        evt.User = new SentryUser();
        evt.ServerName = null;

        if (evt.Message is not null)
        {
            evt.Message = new SentryMessage
            {
                Message = PiiScrubber.Scrub(evt.Message.Message),
                Formatted = PiiScrubber.Scrub(evt.Message.Formatted),
            };
        }

        if (evt.SentryExceptions is not null)
        {
            foreach (var ex in evt.SentryExceptions)
            {
                ex.Value = PiiScrubber.Scrub(ex.Value);
            }
        }

        foreach (var key in evt.Extra.Keys.ToList())
        {
            evt.SetExtra(key, evt.Extra[key] is string s ? PiiScrubber.Scrub(s) : Redacted(evt.Extra[key]));
        }

        return evt;
    }

    public static Breadcrumb? ScrubBreadcrumb(Breadcrumb crumb)
    {
        var data = crumb.Data?.ToDictionary(kv => kv.Key, kv => PiiScrubber.Scrub(kv.Value) ?? string.Empty);
        return new Breadcrumb(
            message: PiiScrubber.Scrub(crumb.Message) ?? string.Empty,
            type: crumb.Type ?? "default",
            data: data,
            category: crumb.Category,
            level: crumb.Level);
    }

    // Non-string extras could hold anything; keep only primitive values.
    private static object? Redacted(object? value) =>
        value is null or bool or int or long or double or decimal ? value : PiiScrubber.Redacted;
}
