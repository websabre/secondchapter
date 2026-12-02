using SecondChapter.ServiceDefaults.Observability;

namespace SecondChapter.UnitTests.Observability;

public class PiiScrubberTests
{
    [Theory]
    [InlineData("OTP sent to +919876543210", "OTP sent to [phone]")]
    [InlineData("OTP sent to +91 98765 43210", "OTP sent to [phone]")]
    [InlineData("call 9876543210 now", "call [phone] now")]
    [InlineData("call 98765-43210 now", "call [phone] now")]
    [InlineData("call 09876543210", "call [phone]")]
    [InlineData("call 919876543210", "call [phone]")]
    [InlineData("uk +447700900123", "uk [phone]")]
    public void Masks_phone_numbers(string input, string expected)
    {
        Assert.Equal(expected, PiiScrubber.Scrub(input));
    }

    [Theory]
    [InlineData("order 1234567890 total")] // 10 digits starting 1: not an Indian mobile
    [InlineData("took 250 ms")]
    [InlineData("id 3fa85f64-5717-4562-b3fc-2c963f66afa6")]
    public void Leaves_non_phone_numbers(string input)
    {
        Assert.Equal(input, PiiScrubber.Scrub(input));
    }

    [Fact]
    public void Masks_jwt_and_bearer_tokens()
    {
        const string jwt = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTYifQ.SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c";
        Assert.Equal("t=[token]", PiiScrubber.Scrub("t=" + jwt));
        Assert.Equal("Authorization: Bearer [token]", PiiScrubber.Scrub("Authorization: Bearer abc.def-123"));
        Assert.DoesNotContain("eyJ", PiiScrubber.Scrub("value " + jwt));
    }

    [Theory]
    [InlineData("/v1/auth/verify?phone=x&otp=123456", "/v1/auth/verify?phone=x&otp=[redacted]")]
    [InlineData("refresh_token=abc123&x=1", "refresh_token=[redacted]&x=1")]
    [InlineData("password: hunter2", "password: [redacted]")]
    [InlineData("api_key=\"s3cr3t\"", "api_key=[redacted]")]
    public void Redacts_secret_pairs(string input, string expected)
    {
        Assert.Equal(expected, PiiScrubber.Scrub(input));
    }

    [Theory]
    [InlineData("login from 203.0.113.42 failed", "login from [ip] failed")]
    [InlineData("from 2001:db8:abcd:12::1 now", "from [ip] now")]
    [InlineData("::ffff:203.0.113.42", "::ffff:[ip]")]
    public void Masks_ip_addresses(string input, string expected)
    {
        Assert.Equal(expected, PiiScrubber.Scrub(input));
    }

    [Fact]
    public void Masks_emails()
    {
        Assert.Equal("user [email] failed", PiiScrubber.Scrub("user reviewer@example.org failed"));
    }

    [Fact]
    public void Handles_null_and_empty()
    {
        Assert.Null(PiiScrubber.Scrub(null));
        Assert.Equal(string.Empty, PiiScrubber.Scrub(string.Empty));
    }
}
