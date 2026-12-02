namespace SecondChapter.Domain.Members;

/// <summary>
/// One refresh token in a rotation family. Only a SHA-256 hash of the token is stored. Using a token
/// rotates it (a new one replaces it); presenting an already-rotated or revoked token again means it was
/// stolen or replayed, and the whole family is revoked.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; private set; }
    public Guid MemberId { get; private set; }
    public Guid FamilyId { get; private set; }
    public string TokenHash { get; private set; } = default!;
    public string DeviceId { get; private set; } = default!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public string? RevokedReason { get; private set; }
    public Guid? ReplacedById { get; private set; }

    private RefreshToken() { }

    public static RefreshToken Issue(Guid memberId, Guid familyId, string tokenHash, string deviceId, DateTimeOffset now, TimeSpan lifetime) => new()
    {
        Id = Guid.CreateVersion7(now),
        MemberId = memberId,
        FamilyId = familyId,
        TokenHash = tokenHash,
        DeviceId = deviceId,
        CreatedAt = now,
        ExpiresAt = now + lifetime,
    };

    public bool IsUsable(DateTimeOffset now) => RevokedAt is null && ReplacedById is null && now < ExpiresAt;

    public void MarkReplaced(Guid replacementId, DateTimeOffset now)
    {
        ReplacedById = replacementId;
        RevokedAt ??= now;
        RevokedReason ??= "rotated";
    }

    public void Revoke(string reason, DateTimeOffset now)
    {
        if (RevokedAt is null)
        {
            RevokedAt = now;
            RevokedReason = reason;
        }
    }
}
