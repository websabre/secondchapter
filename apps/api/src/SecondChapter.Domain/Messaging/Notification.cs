namespace SecondChapter.Domain.Messaging;

/// <summary>
/// FR-52: alerts only for real events from live members, and each opens the item it is about
/// (TargetType + TargetId). No teaser notifications: there is no type for "someone viewed you" or similar.
/// </summary>
public sealed class Notification
{
    public static class Types
    {
        public const string LikeReceived = "like_received";
        public const string MatchCreated = "match_created";
        public const string MessageReceived = "message_received";
        public const string RevealRequested = "reveal_requested";
        public const string RevealOpened = "reveal_opened";
        public const string NumberRequest = "number_request";
        public const string VerificationDecided = "verification_decided";
        public const string PhotoDecided = "photo_decided";
        public const string ReportOutcome = "report_outcome";
        public const string SupportReply = "support_reply";
        public const string SafetyWarning = "safety_warning";

        /// <summary>System event (no actor): an automatic renewal is due soon.</summary>
        public const string PlanRenewing = "plan_renewing";

        /// <summary>System event (no actor): the free-Plus pilot ends within 7 days (owner decision I-Q2).</summary>
        public const string PilotEnding = "pilot_ending";
    }

    public static class Targets
    {
        public const string Request = "request";
        public const string Match = "match";
        public const string Verification = "verification";
        public const string Photo = "photo";
        public const string Report = "report";
        public const string Ticket = "ticket";
        public const string Plan = "plan";
    }

    public Guid Id { get; private set; }
    public Guid MemberId { get; private set; }
    public string Type { get; private set; } = default!;
    public Guid? ActorId { get; private set; }
    public string TargetType { get; private set; } = default!;
    public Guid TargetId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ReadAt { get; private set; }

    private Notification() { }

    public static Notification Create(Guid memberId, string type, Guid? actorId, string targetType, Guid targetId, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        MemberId = memberId,
        Type = type,
        ActorId = actorId,
        TargetType = targetType,
        TargetId = targetId,
        CreatedAt = now,
    };

    public void MarkRead(DateTimeOffset now) => ReadAt ??= now;
}
