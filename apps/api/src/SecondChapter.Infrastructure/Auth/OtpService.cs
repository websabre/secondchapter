using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Common;
using StackExchange.Redis;

namespace SecondChapter.Infrastructure.Auth;

public sealed class OtpOptions
{
    public const string SectionName = "Otp";

    /// <summary>Secret used to HMAC codes, phones, devices and IPs before they touch Redis. Required.</summary>
    public string Pepper { get; set; } = string.Empty;

    /// <summary>Use the in-memory fake sender for both channels. Refused in Production.</summary>
    public bool UseFakeSender { get; set; }

    /// <summary>
    /// Development only (startup refuses it elsewhere): a fixed 6-digit code for the numbers in
    /// <see cref="DemoPhones"/>, so demo accounts sign in without reading the fake inbox. Everything else is
    /// unchanged: the code is hashed, single-use, expires and counts attempts and rate limits. Empty means off.
    /// </summary>
    public string DemoCode { get; set; } = string.Empty;

    /// <summary>Numbers that get <see cref="DemoCode"/>, as 10-digit Indian mobiles or E.164.</summary>
    public List<string> DemoPhones { get; set; } = [];

    public bool IsDemoPhone(PhoneNumber phone) =>
        DemoCode.Length > 0 && DemoPhones.Any(d => PhoneNumber.TryParse(d, out var p) && p.E164 == phone.E164);

    public int CodeLifetimeSeconds { get; set; } = 300;      // 5-minute expiry
    public int MaxAttempts { get; set; } = 5;                // then the phone is locked
    public int LockMinutes { get; set; } = 15;
    public int ResendCooldownSeconds { get; set; } = 30;     // the app's resend timer
    public int MaxPerPhonePer10Minutes { get; set; } = 3;
    public int MaxPerPhonePerDay { get; set; } = 10;
    public int MaxPerDevicePerHour { get; set; } = 5;
    public int MaxPerIpPerHour { get; set; } = 20;           // generous: mobile carriers share IPs (CGNAT)

    /// <summary>Pumping circuit breaker: no more sends today once reached (alerts fire before that).</summary>
    public int MaxSendsPerDayGlobal { get; set; } = 5000;
}

public enum OtpError
{
    None,
    RateLimited,
    PhoneLocked,
    ChannelUnavailable,
    SendFailed,
    CodeInvalid,
    CodeExpired,
}

public sealed record OtpRequestResult(OtpError Error, int RetryAfterSeconds, OtpChannel Channel, OtpChannel? Fallback, int ExpiresInSeconds);

public sealed record OtpVerifyResult(OtpError Error, int AttemptsLeft, int RetryAfterSeconds)
{
    public bool Ok => Error == OtpError.None;
}

/// <summary>
/// Phone OTP: random 6-digit code, stored only as an HMAC with a 5-minute expiry, 5 attempts then a lock,
/// a resend cooldown, rate limits by phone, device and IP, India-only numbers and a global daily cap against
/// SMS pumping. Phones, devices and IPs are HMAC-ed before they become Redis keys; nothing is logged in clear.
/// </summary>
public sealed class OtpService(
    IConnectionMultiplexer redis,
    IOpsCounters counters,
    IEnumerable<IOtpSender> senders,
    IOptions<OtpOptions> options,
    TimeProvider clock,
    ILogger<OtpService> logger)
{
    // INCR with expiry set on first use, atomically.
    private const string IncrementScript =
        "local c = redis.call('INCR', KEYS[1]) if c == 1 then redis.call('PEXPIRE', KEYS[1], ARGV[1]) end return c";

    private OtpOptions O => options.Value;
    private IDatabase Db => redis.GetDatabase();

    public IReadOnlyList<OtpChannel> AvailableChannels =>
        senders.Select(s => s.Channel).Distinct().OrderBy(c => c).ToList();

    public async Task<OtpRequestResult> RequestAsync(
        PhoneNumber phone, OtpChannel channel, string deviceId, string? ip, string language, CancellationToken ct = default)
    {
        var p = Hash("phone", phone.E164);
        var fallback = channel == OtpChannel.WhatsApp && AvailableChannels.Contains(OtpChannel.Sms) ? OtpChannel.Sms : (OtpChannel?)null;

        var lockTtl = await Db.KeyTimeToLiveAsync($"otp:lock:{p}");
        if (lockTtl is { } l)
        {
            return new(OtpError.PhoneLocked, Seconds(l), channel, fallback, 0);
        }

        var cooldown = await Db.KeyTimeToLiveAsync($"otp:cooldown:{p}");
        if (cooldown is { } c)
        {
            return new(OtpError.RateLimited, Seconds(c), channel, fallback, 0);
        }

        var day = clock.GetUtcNow().ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
        var limits = new (string Key, int Max, TimeSpan Window)[]
        {
            ($"otp:rl:ip:{Hash("ip", ip ?? "none")}", O.MaxPerIpPerHour, TimeSpan.FromHours(1)),
            ($"otp:rl:dev:{Hash("device", deviceId)}", O.MaxPerDevicePerHour, TimeSpan.FromHours(1)),
            ($"otp:rl:p10:{p}", O.MaxPerPhonePer10Minutes, TimeSpan.FromMinutes(10)),
            ($"otp:rl:pday:{p}", O.MaxPerPhonePerDay, TimeSpan.FromDays(1)),
            ($"otp:global:{day}", O.MaxSendsPerDayGlobal, TimeSpan.FromDays(2)),
        };
        foreach (var (key, max, window) in limits)
        {
            var count = (long)await Db.ScriptEvaluateAsync(IncrementScript, [key], [(long)window.TotalMilliseconds]);
            if (count > max)
            {
                if (key.StartsWith("otp:global:", StringComparison.Ordinal))
                {
                    logger.LogError("OTP global daily cap reached; sends paused (possible SMS pumping)");
                }

                var ttl = await Db.KeyTimeToLiveAsync(key);
                return new(OtpError.RateLimited, ttl is { } t ? Seconds(t) : (int)window.TotalSeconds, channel, fallback, 0);
            }
        }

        var sender = senders.FirstOrDefault(s => s.Channel == channel);
        if (sender is null)
        {
            return new(OtpError.ChannelUnavailable, 0, channel, fallback, 0);
        }

        var code = O.IsDemoPhone(phone)
            ? O.DemoCode
            : RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
        var challenge = JsonSerializer.Serialize(new Challenge(Hash("code", phone.E164 + ":" + code), 0, Hash("device", deviceId)));
        var lifetime = TimeSpan.FromSeconds(O.CodeLifetimeSeconds);
        await Db.StringSetAsync($"otp:ch:{p}", challenge, lifetime); // a resend replaces the previous code
        if (O.ResendCooldownSeconds > 0)
        {
            await Db.StringSetAsync($"otp:cooldown:{p}", "1", TimeSpan.FromSeconds(O.ResendCooldownSeconds));
        }

        if (!await sender.SendAsync(phone, code, language, ct))
        {
            await Db.KeyDeleteAsync([$"otp:ch:{p}", $"otp:cooldown:{p}"]);
            logger.LogWarning("OTP send failed on {Channel}", channel);
            await counters.IncrementAsync(OpsCounterNames.OtpFailed);
            return new(OtpError.SendFailed, 0, channel, fallback, 0);
        }

        logger.LogInformation("OTP sent on {Channel}", channel);
        await counters.IncrementAsync(OpsCounterNames.OtpSent);
        return new(OtpError.None, O.ResendCooldownSeconds, channel, fallback, O.CodeLifetimeSeconds);
    }

    public async Task<OtpVerifyResult> VerifyAsync(PhoneNumber phone, string? code, string deviceId, CancellationToken ct = default)
    {
        var p = Hash("phone", phone.E164);
        var lockTtl = await Db.KeyTimeToLiveAsync($"otp:lock:{p}");
        if (lockTtl is { } l)
        {
            return new(OtpError.PhoneLocked, 0, Seconds(l));
        }

        var key = $"otp:ch:{p}";
        var raw = await Db.StringGetAsync(key);
        if (raw.IsNullOrEmpty)
        {
            return new(OtpError.CodeExpired, 0, 0);
        }

        var challenge = JsonSerializer.Deserialize<Challenge>(raw.ToString())!;
        var clean = new string((code ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        var codeOk = clean.Length == 6 && FixedEquals(challenge.CodeHash, Hash("code", phone.E164 + ":" + clean));
        var deviceOk = FixedEquals(challenge.DeviceHash, Hash("device", deviceId));

        if (codeOk && deviceOk)
        {
            await Db.KeyDeleteAsync(key); // single use
            return new(OtpError.None, O.MaxAttempts, 0);
        }

        var attempts = challenge.Attempts + 1;
        if (attempts >= O.MaxAttempts)
        {
            await Db.KeyDeleteAsync(key);
            await Db.StringSetAsync($"otp:lock:{p}", "1", TimeSpan.FromMinutes(O.LockMinutes));
            logger.LogWarning("Phone locked after {Attempts} wrong OTP attempts", attempts);
            return new(OtpError.PhoneLocked, 0, O.LockMinutes * 60);
        }

        await Db.StringSetAsync(key, JsonSerializer.Serialize(challenge with { Attempts = attempts }), expiry: null, keepTtl: true);
        return new(OtpError.CodeInvalid, O.MaxAttempts - attempts, 0);
    }

    private string Hash(string purpose, string value)
    {
        var bytes = HMACSHA256.HashData(Encoding.UTF8.GetBytes(O.Pepper), Encoding.UTF8.GetBytes(purpose + "|" + value));
        return Convert.ToHexStringLower(bytes);
    }

    private static bool FixedEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a), Encoding.ASCII.GetBytes(b));

    private static int Seconds(TimeSpan t) => Math.Max(1, (int)Math.Ceiling(t.TotalSeconds));

    private sealed record Challenge(string CodeHash, int Attempts, string DeviceHash);
}
