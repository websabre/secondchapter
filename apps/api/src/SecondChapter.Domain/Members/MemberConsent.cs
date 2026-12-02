namespace SecondChapter.Domain.Members;

/// <summary>
/// A consent the member gave for one purpose, with the exact wording shown (purpose limits).
/// Withdrawal is recorded, never deleted, while the account exists.
/// </summary>
public sealed class MemberConsent
{
    public Guid Id { get; private set; }
    public Guid MemberId { get; private set; }
    public string Purpose { get; private set; } = default!;
    public int Version { get; private set; }
    public string Language { get; private set; } = default!;
    public string Text { get; private set; } = default!;
    public DateTimeOffset GrantedAt { get; private set; }
    public DateTimeOffset? WithdrawnAt { get; private set; }

    private MemberConsent() { }

    public static MemberConsent Grant(Guid memberId, string purpose, int version, string language, string text, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        MemberId = memberId,
        Purpose = purpose,
        Version = version,
        Language = language,
        Text = text,
        GrantedAt = now,
    };

    public void Withdraw(DateTimeOffset now) => WithdrawnAt ??= now;
}
