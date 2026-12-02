namespace SecondChapter.Api.Common;

/// <summary>
/// Stable error codes the apps translate into the user's language. Every error response is
/// application/problem+json with a "code" extension. Never rename a code; add new ones.
/// </summary>
public static class ApiErrors
{
    public const string Validation = "validation_failed";
    public const string InvalidPhone = "invalid_phone";
    public const string InvalidName = "invalid_name";
    public const string InvalidCity = "invalid_city";
    public const string ConsentRequired = "consent_required";
    public const string UnknownConsentVersion = "unknown_consent_version";
    public const string CaptchaFailed = "captcha_failed";
    public const string RateLimited = "rate_limited";
    public const string StaffForbidden = "staff_forbidden";

    public static IResult Problem(int status, string code, string title, IDictionary<string, object?>? extra = null)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = code };
        if (extra is not null)
        {
            foreach (var (k, v) in extra)
            {
                extensions[k] = v;
            }
        }

        return Results.Problem(statusCode: status, title: title, extensions: extensions);
    }

    public static IResult BadRequest(string code, string title) => Problem(StatusCodes.Status400BadRequest, code, title);
}
