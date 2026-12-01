using Sentry;
using SecondChapter.ServiceDefaults.Observability;

namespace SecondChapter.UnitTests.Observability;

public class SentryScrubbingTests
{
    [Fact]
    public void Drops_request_body_cookies_query_user_and_sensitive_headers()
    {
        var evt = new SentryEvent(new InvalidOperationException("failed for +919876543210"))
        {
            Message = new SentryMessage { Formatted = "OTP 123456 for 9876543210", Message = "OTP {Code} for {Phone}" },
            User = new SentryUser { Id = "member-1", IpAddress = "203.0.113.9" },
            ServerName = "staging-1",
        };
        evt.Request.Data = "{\"phone\":\"+919876543210\"}";
        evt.Request.QueryString = "otp=123456";
        evt.Request.Cookies = "session=abc";
        evt.Request.Url = "https://api.example.test/v1/auth?token=abc";
        evt.Request.Headers["Authorization"] = "Bearer abc";
        evt.Request.Headers["X-Internal-Key"] = "k";
        evt.Request.Headers["X-Forwarded-For"] = "203.0.113.9";
        evt.Request.Headers["Accept"] = "application/json";
        evt.SentryExceptions = [new Sentry.Protocol.SentryException { Value = "failed for +919876543210" }];
        evt.SetExtra("phone", "9876543210");
        evt.SetExtra("payload", new { body = "secret" });
        evt.SetExtra("count", 3);

        var result = SentryScrubbing.ScrubEvent(evt)!;

        Assert.Null(result.Request.Data);
        Assert.Null(result.Request.QueryString);
        Assert.Null(result.Request.Cookies);
        Assert.Equal("https://api.example.test/v1/auth?token=[redacted]", result.Request.Url);
        Assert.False(result.Request.Headers.ContainsKey("Authorization"));
        Assert.False(result.Request.Headers.ContainsKey("X-Internal-Key"));
        Assert.False(result.Request.Headers.ContainsKey("X-Forwarded-For"));
        Assert.True(result.Request.Headers.ContainsKey("Accept"));
        Assert.Null(result.User.Id);
        Assert.Null(result.User.IpAddress);
        Assert.Null(result.ServerName);
        Assert.Equal("OTP 123456 for [phone]", result.Message!.Formatted);
        Assert.Equal("failed for [phone]", result.SentryExceptions!.Single().Value);
        Assert.Equal("[phone]", result.Extra["phone"]);
        Assert.Equal(PiiScrubber.Redacted, result.Extra["payload"]);
        Assert.Equal(3, result.Extra["count"]);
    }

    [Fact]
    public void Scrubs_breadcrumb_message_and_data()
    {
        var crumb = new Breadcrumb("sent to 9876543210", "http",
            new Dictionary<string, string> { ["url"] = "/v1/x?otp=1234" }, "http", BreadcrumbLevel.Info);

        var result = SentryScrubbing.ScrubBreadcrumb(crumb)!;

        Assert.Equal("sent to [phone]", result.Message);
        Assert.Equal("/v1/x?otp=[redacted]", result.Data!["url"]);
        Assert.Equal("http", result.Category);
    }
}
