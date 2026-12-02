using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Application.Abstractions;
using SecondChapter.Infrastructure.Auth;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Auth;

/// <summary>FR-01 acceptance: sign-in, resend and fallback, hashing/expiry/attempts, and abuse limits.</summary>
[Collection(ApiCollection.Name)]
public class OtpTests(ApiFixture fixture)
{
    private static Dictionary<string, string> Otp(params (string Key, int Value)[] values) =>
        values.ToDictionary(v => $"Otp:{v.Key}", v => v.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public async Task New_member_signs_in_with_a_whatsapp_code_and_sees_the_sms_fallback()
    {
        await using var factory = fixture.CreateFactory(settings: Otp(("ResendCooldownSeconds", 0)));
        var app = new AuthTestClient(factory);

        var sent = await app.RequestCodeAsync();
        Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);
        var body = await sent.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("whatsapp", body.GetProperty("channel").GetString());
        Assert.Equal("sms", body.GetProperty("fallbackChannel").GetString());
        Assert.Equal(0, body.GetProperty("resendAfterSeconds").GetInt32()); // cooldown set to 0 for this test
        Assert.Equal(300, body.GetProperty("expiresInSeconds").GetInt32());
        Assert.Equal("••••" + app.Phone[^4..], body.GetProperty("maskedPhone").GetString());

        var verified = await app.VerifyAsync(app.LatestCode());
        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
        var signedIn = await verified.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(signedIn.GetProperty("isNewMember").GetBoolean());
        Assert.True(signedIn.GetProperty("onboarding").GetProperty("needsConsent").GetBoolean());
        Assert.True(signedIn.GetProperty("onboarding").GetProperty("needsIdentity").GetBoolean());

        // Same phone again: same account, not a new one (one person, one account).
        var again = new AuthTestClient(factory) { Phone = app.Phone };
        var second = await again.SignInAsync();
        Assert.False(second.GetProperty("isNewMember").GetBoolean());
        Assert.Equal(signedIn.GetProperty("memberId").GetGuid(), second.GetProperty("memberId").GetGuid());
    }

    [Fact]
    public async Task Wrong_code_counts_down_and_the_fifth_locks_the_phone()
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.RequestCodeAsync();
        var right = app.LatestCode();
        var wrong = right == "000000" ? "111111" : "000000";

        for (var left = 4; left >= 1; left--)
        {
            var r = await app.VerifyAsync(wrong);
            Assert.Equal("code_invalid", await CodeOf(r));
            Assert.Equal(left, (await Json(r)).GetProperty("attemptsLeft").GetInt32());
        }

        var locked = await app.VerifyAsync(wrong);
        Assert.Equal(HttpStatusCode.Locked, locked.StatusCode);
        Assert.Equal("phone_locked", await CodeOf(locked));

        // The right code no longer works, and no new code can be sent while locked.
        Assert.Equal("phone_locked", await CodeOf(await app.VerifyAsync(right)));
        Assert.Equal("phone_locked", await CodeOf(await app.RequestCodeAsync()));
    }

    [Fact]
    public async Task Code_expires()
    {
        await using var factory = fixture.CreateFactory(settings: Otp(("CodeLifetimeSeconds", 1)));
        var app = new AuthTestClient(factory);
        await app.RequestCodeAsync();
        var code = app.LatestCode();
        await Task.Delay(1600);

        var r = await app.VerifyAsync(code);
        Assert.Equal("code_expired", await CodeOf(r));
    }

    [Fact]
    public async Task Code_is_single_use_and_bound_to_the_device_that_asked()
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.RequestCodeAsync();
        var code = app.LatestCode();

        Assert.Equal("code_invalid", await CodeOf(await app.VerifyAsync(code, deviceId: Guid.NewGuid().ToString())));
        Assert.Equal(HttpStatusCode.OK, (await app.VerifyAsync(code)).StatusCode);
        Assert.Equal("code_expired", await CodeOf(await app.VerifyAsync(code)));
    }

    [Fact]
    public async Task Resend_waits_for_the_cooldown_and_replaces_the_old_code()
    {
        await using var cooled = fixture.CreateFactory();
        var app = new AuthTestClient(cooled);
        await app.RequestCodeAsync();
        var tooSoon = await app.RequestCodeAsync();
        Assert.Equal(HttpStatusCode.TooManyRequests, tooSoon.StatusCode);
        Assert.InRange((await Json(tooSoon)).GetProperty("retryAfterSeconds").GetInt32(), 1, 30);

        await using var factory = fixture.CreateFactory(settings: Otp(("ResendCooldownSeconds", 0)));
        var other = new AuthTestClient(factory);
        await other.RequestCodeAsync();
        var first = other.LatestCode();
        await other.RequestCodeAsync();
        var second = other.LatestCode();
        if (first != second)
        {
            Assert.Equal("code_invalid", await CodeOf(await other.VerifyAsync(first)));
        }

        Assert.Equal(HttpStatusCode.OK, (await other.VerifyAsync(second)).StatusCode);
    }

    [Fact]
    public async Task Whatsapp_failure_offers_sms_and_sms_works()
    {
        await using var factory = fixture.CreateFactory(settings: Otp(("ResendCooldownSeconds", 0)));
        var inbox = factory.Services.GetRequiredService<FakeOtpInbox>();
        inbox.Failing[OtpChannel.WhatsApp] = true;
        try
        {
            var app = new AuthTestClient(factory);
            var failed = await app.RequestCodeAsync("whatsapp");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
            Assert.Equal("send_failed", await CodeOf(failed));
            Assert.Equal("sms", (await Json(failed)).GetProperty("fallbackChannel").GetString());

            var sms = await app.RequestCodeAsync("sms");
            Assert.Equal(HttpStatusCode.Accepted, sms.StatusCode);
            Assert.Equal("sms", (await Json(sms)).GetProperty("channel").GetString());
            Assert.Equal(HttpStatusCode.OK, (await app.VerifyAsync(app.LatestCode())).StatusCode);
        }
        finally
        {
            inbox.Failing[OtpChannel.WhatsApp] = false;
        }
    }

    [Theory]
    [InlineData("+14155550123")] // international numbers are refused: no SMS pumping abroad
    [InlineData("12345")]
    public async Task Only_indian_mobiles_get_codes(string phone)
    {
        await using var factory = fixture.CreateFactory();
        Assert.Equal("invalid_phone", await CodeOf(await new AuthTestClient(factory).RequestCodeAsync(phone: phone)));
    }

    [Fact]
    public async Task No_code_without_app_attestation()
    {
        await using var factory = fixture.CreateFactory();
        var r = await new AuthTestClient(factory).RequestCodeAsync(attestation: "forged");
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Equal("attestation_failed", await CodeOf(r));
    }

    [Fact]
    public async Task Per_phone_limit()
    {
        await using var factory = fixture.CreateFactory(settings: Otp(("ResendCooldownSeconds", 0), ("MaxPerPhonePer10Minutes", 3)));
        var app = new AuthTestClient(factory);
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await app.RequestCodeAsync()).StatusCode);
        }

        Assert.Equal("rate_limited", await CodeOf(await app.RequestCodeAsync()));
    }

    [Fact]
    public async Task Per_device_limit_across_many_phones()
    {
        await using var factory = fixture.CreateFactory(settings: Otp(("MaxPerDevicePerHour", 2)));
        var device = Guid.NewGuid().ToString();
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await new AuthTestClient(factory) { DeviceId = device }.RequestCodeAsync()).StatusCode);
        }

        Assert.Equal("rate_limited", await CodeOf(await new AuthTestClient(factory) { DeviceId = device }.RequestCodeAsync()));
    }

    [Fact]
    public async Task Per_ip_limit_across_many_phones_and_devices()
    {
        await using var factory = fixture.CreateFactory();
        // The test server has no client IP, so every request shares one "ip" bucket: start from empty.
        await fixture.FlushRedisAsync();
        await using var limited = fixture.CreateFactory(settings: Otp(("MaxPerIpPerHour", 2)));
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await new AuthTestClient(limited).RequestCodeAsync()).StatusCode);
        }

        Assert.Equal("rate_limited", await CodeOf(await new AuthTestClient(limited).RequestCodeAsync()));
        await fixture.FlushRedisAsync();
    }

    [Fact]
    public async Task Global_daily_cap_stops_sends_against_pumping()
    {
        await using var factory = fixture.CreateFactory(settings: Otp(("MaxSendsPerDayGlobal", 2)));
        await fixture.FlushRedisAsync();
        Assert.Equal(HttpStatusCode.Accepted, (await new AuthTestClient(factory).RequestCodeAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await new AuthTestClient(factory).RequestCodeAsync()).StatusCode);

        Assert.Equal("rate_limited", await CodeOf(await new AuthTestClient(factory).RequestCodeAsync()));
        Assert.Contains("global daily cap", fixture.Logs.All);
        await fixture.FlushRedisAsync();
    }

    [Fact]
    public async Task Code_guessing_from_one_ip_is_rate_limited_at_the_endpoint()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string> { ["RateLimits:AuthPerIpPer10Min"] = "5" });
        var app = new AuthTestClient(factory);
        HttpResponseMessage last = default!;
        for (var i = 0; i < 6; i++)
        {
            app.Phone = NewPhone();
            last = await app.VerifyAsync("123456");
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last.StatusCode);
    }

    [Fact]
    public async Task Codes_and_phone_numbers_never_reach_the_logs()
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.SignInAsync();
        var code = app.LatestCode();

        var logs = fixture.Logs.All;
        Assert.DoesNotContain(app.Phone, logs);
        Assert.DoesNotContain(code, logs);
    }

    [Fact]
    public async Task Invalid_device_id_is_refused()
    {
        await using var factory = fixture.CreateFactory();
        var r = await new AuthTestClient(factory) { DeviceId = "not-a-uuid" }.RequestCodeAsync();
        Assert.Equal("invalid_device", await CodeOf(r));
    }
}
