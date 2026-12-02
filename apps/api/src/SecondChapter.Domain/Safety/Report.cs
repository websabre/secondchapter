namespace SecondChapter.Domain.Safety;

public enum ReportStatus { Open = 1, Resolved = 2 }

/// <summary>
/// FR-60: report from a member (or an automatic chat flag, with no reporter). The reporter sees the outcome
/// within 24 hours (DueAt); the admin queue sorts by it and marks overdue reports.
/// </summary>
public sealed class Report
{
    public static readonly TimeSpan OutcomeWindow = TimeSpan.FromHours(24);

    public static class Reasons
    {
        public static readonly IReadOnlyList<string> All =
            ["fake_profile", "scam_or_money", "harassment", "inappropriate_photos", "married", "underage", "other",
             // automatic flags from chat:
             "auto_investment", "auto_escort", "auto_money_request"];
    }

    public static class Outcomes
    {
        public const string NoAction = "no_action";
        public const string Warned = "warned";
        public const string ContentRemoved = "content_removed";
        public const string VerificationRevoked = "verification_revoked";
        public const string Suspended = "suspended";

        public static readonly IReadOnlyList<string> All = [NoAction, Warned, ContentRemoved, VerificationRevoked, Suspended];
    }

    public Guid Id { get; private set; }
    public Guid? ReporterId { get; private set; }
    public Guid TargetMemberId { get; private set; }
    public Guid? MatchId { get; private set; }
    public Guid? MessageId { get; private set; }
    public string Reason { get; private set; } = default!;
    public string? Note { get; private set; }
    public ReportStatus Status { get; private set; }
    public string? Outcome { get; private set; }
    public string? OutcomeNote { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset DueAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }
    public Guid? ResolvedBy { get; private set; }

    private Report() { }

    public static Report Create(Guid? reporterId, Guid target, string reason, string? note, Guid? matchId, Guid? messageId, DateTimeOffset now)
    {
        if (!Reasons.All.Contains(reason))
        {
            throw new ArgumentException("Choose a reason.", nameof(reason));
        }

        if (reporterId == target)
        {
            throw new ArgumentException("You cannot report yourself.");
        }

        return new Report
        {
            Id = Guid.CreateVersion7(now),
            ReporterId = reporterId,
            TargetMemberId = target,
            MatchId = matchId,
            MessageId = messageId,
            Reason = reason,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, 1000)],
            Status = ReportStatus.Open,
            CreatedAt = now,
            DueAt = now + OutcomeWindow,
        };
    }

    public bool IsOverdue(DateTimeOffset now) => Status == ReportStatus.Open && now > DueAt;

    public void Resolve(Guid staffId, string outcome, string? note, DateTimeOffset now)
    {
        if (Status != ReportStatus.Open)
        {
            throw new InvalidOperationException("This report is already resolved.");
        }

        if (!Outcomes.All.Contains(outcome))
        {
            throw new ArgumentException("Choose an outcome.", nameof(outcome));
        }

        Status = ReportStatus.Resolved;
        Outcome = outcome;
        OutcomeNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, 500)];
        ResolvedAt = now;
        ResolvedBy = staffId;
    }
}
