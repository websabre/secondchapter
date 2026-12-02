using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SecondChapter.Domain.Members;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Auth";
    public const string Issuer = "second-chapter-api";
    public const string Audience = "second-chapter-app";

    /// <summary>HMAC-SHA256 signing key, at least 32 bytes. Secret; different per environment.</summary>
    public string JwtSigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;

    public SymmetricSecurityKey SecurityKey() => new(Encoding.UTF8.GetBytes(JwtSigningKey));
}

public enum TokenError
{
    None,
    Invalid,
    Reused,
    AccountInactive,
}

public sealed record TokenPair(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);

public sealed record RefreshResult(TokenError Error, TokenPair? Tokens, Guid? MemberId);

/// <summary>Short-lived JWT access tokens and rotating, revocable refresh tokens (stored hashed).</summary>
public sealed class TokenService(AppDbContext db, IOptions<JwtOptions> options, TimeProvider clock)
{
    private JwtOptions O => options.Value;

    public async Task<TokenPair> IssueAsync(Member member, string deviceId, CancellationToken ct = default)
    {
        var (pair, token) = Create(member.Id, Guid.CreateVersion7(), deviceId);
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync(ct);
        return pair;
    }

    public async Task<RefreshResult> RefreshAsync(string? refreshToken, string deviceId, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(refreshToken) || refreshToken.Length > 100)
        {
            return new(TokenError.Invalid, null, null);
        }

        var now = clock.GetUtcNow();
        var existing = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == HashToken(refreshToken), ct);
        if (existing is null)
        {
            return new(TokenError.Invalid, null, null);
        }

        if (existing.ReplacedById is not null || existing.DeviceId != deviceId)
        {
            // A rotated token presented again, or a token used from another device: treat as stolen.
            await RevokeFamilyAsync(existing.FamilyId, "reuse_detected", ct);
            return new(TokenError.Reused, null, existing.MemberId);
        }

        if (!existing.IsUsable(now))
        {
            return new(TokenError.Invalid, null, existing.MemberId);
        }

        var member = await db.Members.SingleOrDefaultAsync(m => m.Id == existing.MemberId, ct);
        if (member is null || !member.CanSignIn)
        {
            await RevokeFamilyAsync(existing.FamilyId, "account_inactive", ct);
            return new(TokenError.AccountInactive, null, existing.MemberId);
        }

        var (pair, next) = Create(member.Id, existing.FamilyId, deviceId);
        db.RefreshTokens.Add(next);
        existing.MarkReplaced(next.Id, now);
        await db.SaveChangesAsync(ct);
        return new(TokenError.None, pair, member.Id);
    }

    /// <summary>Log out: revokes the whole family of the presented token (this device's session).</summary>
    public async Task LogoutAsync(string? refreshToken, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(refreshToken))
        {
            return;
        }

        var existing = await db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == HashToken(refreshToken), ct);
        if (existing is not null)
        {
            await RevokeFamilyAsync(existing.FamilyId, "logout", ct);
        }
    }

    public async Task RevokeAllForMemberAsync(Guid memberId, string reason, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        await db.RefreshTokens.Where(t => t.MemberId == memberId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now).SetProperty(t => t.RevokedReason, reason), ct);
    }

    private async Task RevokeFamilyAsync(Guid familyId, string reason, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await db.RefreshTokens.Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now).SetProperty(t => t.RevokedReason, reason), ct);
    }

    private (TokenPair Pair, RefreshToken Entity) Create(Guid memberId, Guid familyId, string deviceId)
    {
        var now = clock.GetUtcNow();
        var accessExpires = now.AddMinutes(O.AccessTokenMinutes);
        var access = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = JwtOptions.Issuer,
            Audience = JwtOptions.Audience,
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, memberId.ToString()), new Claim("sid", familyId.ToString())]),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = accessExpires.UtcDateTime,
            SigningCredentials = new SigningCredentials(O.SecurityKey(), SecurityAlgorithms.HmacSha256),
        });

        var raw = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var lifetime = TimeSpan.FromDays(O.RefreshTokenDays);
        var entity = RefreshToken.Issue(memberId, familyId, HashToken(raw), deviceId, now, lifetime);
        return (new TokenPair(access, accessExpires, raw, now + lifetime), entity);
    }

    public static string HashToken(string raw) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
}
