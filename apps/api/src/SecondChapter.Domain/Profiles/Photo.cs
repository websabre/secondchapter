namespace SecondChapter.Domain.Profiles;

/// <summary>
/// A member photo. Stored encrypted in private storage twice: a clear copy (rung 2) and a heavily blurred copy
/// (rung 1), both re-encoded without metadata (no GPS). Shown to others only after a person approves it (FR-61).
/// </summary>
public sealed class Photo
{
    public const int MaxPerMember = 6;
    public const long MaxBytes = 8 * 1024 * 1024;

    public Guid Id { get; private set; }
    public Guid MemberId { get; private set; }
    public int Position { get; private set; }
    public string ClearKey { get; private set; } = default!;
    public string BlurredKey { get; private set; } = default!;
    public ModerationStatus Status { get; private set; }
    public string? ReasonCode { get; private set; }
    public string? AppealNote { get; private set; }
    public Guid? ReviewerId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }

    private Photo() { }

    public static Photo Create(Guid memberId, int position, DateTimeOffset now)
    {
        var token = Guid.NewGuid().ToString("N");
        return new Photo
        {
            Id = Guid.CreateVersion7(now),
            MemberId = memberId,
            Position = position,
            ClearKey = $"photos/{token}",
            BlurredKey = $"photos/{token}-b",
            Status = ModerationStatus.Pending,
            CreatedAt = now,
        };
    }

    public void MoveTo(int position) => Position = position;

    public void Decide(Guid reviewerId, bool approve, string? reason, DateTimeOffset now)
    {
        if (Status is not (ModerationStatus.Pending or ModerationStatus.Appealed))
        {
            throw new InvalidOperationException("This photo has already been decided.");
        }

        if (!approve && !ModerationReasons.Photo.Contains(reason ?? string.Empty))
        {
            throw new ArgumentException("Choose a reason.", nameof(reason));
        }

        Status = approve ? ModerationStatus.Approved : ModerationStatus.Rejected;
        ReasonCode = approve ? null : reason;
        ReviewerId = reviewerId;
        DecidedAt = now;
    }

    public void Appeal(string? note)
    {
        if (Status != ModerationStatus.Rejected)
        {
            throw new InvalidOperationException("Only a rejected photo can be appealed.");
        }

        Status = ModerationStatus.Appealed;
        AppealNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, 500)];
    }
}
