using SecondChapter.Domain.Ops;
using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Common;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Common;
using SecondChapter.Domain.Members;
using SecondChapter.Infrastructure.Auth;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Auth;

/// <summary>FR-01: phone OTP sign-in (WhatsApp first, SMS fallback), JWT and rotating refresh tokens.</summary>
public static class AuthEndpoints
{
    public const string RateLimitPolicy = "auth";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/v1/auth").WithTags("Auth").RequireRateLimiting(RateLimitPolicy);

        auth.MapPost("/otp/request", RequestOtpAsync).WithName("RequestOtp")
            .WithSummary("Send a 6-digit code by WhatsApp (default) or SMS. Requires app attestation.")
            .Produces<OtpSent>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests).ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        auth.MapPost("/otp/verify", VerifyOtpAsync).WithName("VerifyOtp")
            .WithSummary("Check the code; signs in, creating the account on first sign-in.")
            .Produces<SignedIn>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status423Locked);

        auth.MapPost("/refresh", RefreshAsync).WithName("RefreshToken")
            .WithSummary("Rotate the refresh token. Reusing an old one signs that session out everywhere.")
            .Produces<TokenResponse>().ProducesProblem(StatusCodes.Status401Unauthorized);

        auth.MapPost("/logout", LogoutAsync).WithName("Logout")
            .WithSummary("Revoke this device's session.").Produces(StatusCodes.Status204NoContent);

        return app;
    }

    public sealed record OtpRequest(string? Phone, string? Channel, string? DeviceId, string? AttestationToken, string? Language);
    public sealed record OtpSent(string Channel, int ResendAfterSeconds, int ExpiresInSeconds, string? FallbackChannel, string MaskedPhone);
    public sealed record OtpVerifyRequest(string? Phone, string? Code, string? DeviceId, string? Language);
    public sealed record TokenResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);
    public sealed record SignedIn(TokenResponse Tokens, Guid MemberId, bool IsNewMember, MeEndpoints.Onboarding Onboarding);
    public sealed record RefreshRequest(string? RefreshToken, string? DeviceId);
    public sealed record LogoutRequest(string? RefreshToken);

    private static async Task<IResult> RequestOtpAsync(
        OtpRequest request, HttpContext http, OtpService otp, IAppAttestationVerifier attestation, CancellationToken ct)
    {
        if (!PhoneNumber.TryParse(request.Phone, out var phone))
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidPhone, "Enter a 10-digit Indian mobile number.");
        }

        if (!IsDeviceId(request.DeviceId))
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidDevice, "Please update the app.");
        }

        if (!await attestation.VerifyAsync(request.AttestationToken, ct))
        {
            return ApiErrors.Problem(StatusCodes.Status403Forbidden, ApiErrors.AttestationFailed, "Please use the official app.");
        }

        var channel = request.Channel?.ToLowerInvariant() == "sms" ? OtpChannel.Sms : OtpChannel.WhatsApp;
        var result = await otp.RequestAsync(phone, channel, request.DeviceId!, http.Connection.RemoteIpAddress?.ToString(),
            Member.NormalizeLanguage(request.Language), ct);

        var fallback = result.Fallback?.ToString().ToLowerInvariant();
        return result.Error switch
        {
            OtpError.None => TypedResults.Accepted((string?)null,
                new OtpSent(Name(result.Channel), result.RetryAfterSeconds, result.ExpiresInSeconds, fallback, phone.Masked)),
            OtpError.PhoneLocked => Wait(StatusCodes.Status423Locked, ApiErrors.PhoneLocked, "Too many wrong codes. Try again later.", result.RetryAfterSeconds),
            OtpError.RateLimited => Wait(StatusCodes.Status429TooManyRequests, ApiErrors.RateLimited, "Please wait before asking for another code.", result.RetryAfterSeconds),
            OtpError.ChannelUnavailable => ApiErrors.Problem(StatusCodes.Status503ServiceUnavailable, ApiErrors.ChannelUnavailable,
                "This way of sending codes is not available.", new Dictionary<string, object?> { ["fallbackChannel"] = fallback }),
            _ => ApiErrors.Problem(StatusCodes.Status503ServiceUnavailable, ApiErrors.SendFailed,
                "We could not send the code.", new Dictionary<string, object?> { ["fallbackChannel"] = fallback }),
        };
    }

    private static async Task<IResult> VerifyOtpAsync(
        OtpVerifyRequest request, OtpService otp, TokenService tokens, AppDbContext db, IAuditWriter audit, TimeProvider clock, IFunnel funnel, CancellationToken ct)
    {
        if (!PhoneNumber.TryParse(request.Phone, out var phone))
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidPhone, "Enter a 10-digit Indian mobile number.");
        }

        if (!IsDeviceId(request.DeviceId))
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidDevice, "Please update the app.");
        }

        var result = await otp.VerifyAsync(phone, request.Code, request.DeviceId!, ct);
        if (!result.Ok)
        {
            return result.Error switch
            {
                OtpError.PhoneLocked => Wait(StatusCodes.Status423Locked, ApiErrors.PhoneLocked, "Too many wrong codes. Try again later.", result.RetryAfterSeconds),
                OtpError.CodeExpired => ApiErrors.BadRequest(ApiErrors.CodeExpired, "That code has expired. Ask for a new one."),
                _ => ApiErrors.Problem(StatusCodes.Status400BadRequest, ApiErrors.CodeInvalid, "That code is not right.",
                    new Dictionary<string, object?> { ["attemptsLeft"] = result.AttemptsLeft }),
            };
        }

        var now = clock.GetUtcNow();
        var member = await db.Members.SingleOrDefaultAsync(m => m.Phone == phone.E164, ct);
        var isNew = member is null;
        if (member is not null && !member.CanSignIn)
        {
            return ApiErrors.Problem(StatusCodes.Status401Unauthorized, ApiErrors.AccountInactive,
                "This account is being deleted. You can sign up again after it is gone.");
        }

        if (member is null)
        {
            member = Member.Create(phone, request.Language ?? "en", now);
            db.Members.Add(member);
            await db.SaveChangesAsync(ct);
            await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{member.Id}", "member.created", now, $"member:{member.Id}"), cancellationToken: ct);
            await funnel.RecordAsync(FunnelEvents.SignedUp, ct);
        }

        var pair = await tokens.IssueAsync(member, request.DeviceId!, ct);
        var onboarding = await MeEndpoints.OnboardingFor(member, db, ct);
        return TypedResults.Ok(new SignedIn(ToResponse(pair), member.Id, isNew, onboarding));
    }

    private static async Task<IResult> RefreshAsync(RefreshRequest request, TokenService tokens, CancellationToken ct)
    {
        if (!IsDeviceId(request.DeviceId))
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidDevice, "Please update the app.");
        }

        var result = await tokens.RefreshAsync(request.RefreshToken, request.DeviceId!, ct);
        return result.Error switch
        {
            TokenError.None => TypedResults.Ok(ToResponse(result.Tokens!)),
            TokenError.Reused => ApiErrors.Problem(StatusCodes.Status401Unauthorized, ApiErrors.TokenReused, "Please sign in again."),
            TokenError.AccountInactive => ApiErrors.Problem(StatusCodes.Status401Unauthorized, ApiErrors.AccountInactive, "Please sign in again."),
            _ => ApiErrors.Problem(StatusCodes.Status401Unauthorized, ApiErrors.TokenInvalid, "Please sign in again."),
        };
    }

    private static async Task<IResult> LogoutAsync(LogoutRequest request, TokenService tokens, CancellationToken ct)
    {
        await tokens.LogoutAsync(request.RefreshToken, ct);
        return TypedResults.NoContent();
    }

    internal static TokenResponse ToResponse(TokenPair p) => new(p.AccessToken, p.AccessTokenExpiresAt, p.RefreshToken, p.RefreshTokenExpiresAt);

    /// <summary>The app sends a random UUID created at install and kept in secure storage.</summary>
    private static bool IsDeviceId(string? deviceId) => Guid.TryParse(deviceId, out _) && deviceId!.Length <= 64;

    private static string Name(OtpChannel c) => c.ToString().ToLowerInvariant();

    private static IResult Wait(int status, string code, string title, int seconds) =>
        ApiErrors.Problem(status, code, title, new Dictionary<string, object?> { ["retryAfterSeconds"] = seconds });
}
