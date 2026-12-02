namespace SecondChapter.Domain.Matching;

public enum RequestKind { Like = 1, NumberRequest = 2, Message = 3 }

public enum RequestStatus { Sent = 1, Seen = 2, Accepted = 3, Declined = 4, Expired = 5, Withdrawn = 6 }

/// <summary>
/// FR-51: every like, number request (rung 3) and message has a visible status and a history. The timestamps
/// are the history: sent, seen, then accepted, declined, expired or withdrawn. Requests are the source of
/// truth for likes; a Match is created when a like is accepted.
/// </summary>
public sealed class Request
{
    public static readonly TimeSpan LikeLifetime = TimeSpan.FromDays(30);
    public static readonly TimeSpan NumberRequestLifetime = TimeSpan.FromDays(14);

    public Guid Id { get; private set; }
    public RequestKind Kind { get; private set; }
    public Guid FromMemberId { get; private set; }
    public Guid ToMemberId { get; private set; }
    public Guid? MatchId { get; private set; }
    public RequestStatus Status { get; private set; }
    public DateTimeOffset SentAt { get; private set; }
    public DateTimeOffset? SeenAt { get; private set; }
    public DateTimeOffset? RespondedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }

    private Request() { }

    public static Request Create(RequestKind kind, Guid from, Guid to, DateTimeOffset now, Guid? matchId = null)
    {
        if (from == to)
        {
            throw new ArgumentException("Cannot send a request to yourself.");
        }

        return new Request
        {
            Id = Guid.CreateVersion7(now),
            Kind = kind,
            FromMemberId = from,
            ToMemberId = to,
            MatchId = matchId,
            Status = RequestStatus.Sent,
            SentAt = now,
            ExpiresAt = now + (kind == RequestKind.NumberRequest ? NumberRequestLifetime : LikeLifetime),
        };
    }

    public bool IsOpen => Status is RequestStatus.Sent or RequestStatus.Seen;

    public void MarkSeen(DateTimeOffset now)
    {
        if (Status == RequestStatus.Sent)
        {
            Status = RequestStatus.Seen;
            SeenAt = now;
        }
    }

    public void Accept(DateTimeOffset now, Guid? matchId = null) => Close(RequestStatus.Accepted, now, matchId);

    public void Decline(DateTimeOffset now) => Close(RequestStatus.Declined, now);

    public void Withdraw(DateTimeOffset now) => Close(RequestStatus.Withdrawn, now);

    public void ExpireIfDue(DateTimeOffset now)
    {
        if (IsOpen && now >= ExpiresAt)
        {
            Close(RequestStatus.Expired, now);
        }
    }

    private void Close(RequestStatus status, DateTimeOffset now, Guid? matchId = null)
    {
        if (!IsOpen)
        {
            throw new InvalidOperationException($"This request is already {Status.ToString().ToLowerInvariant()}.");
        }

        SeenAt ??= now;
        Status = status;
        RespondedAt = now;
        MatchId ??= matchId;
    }
}
