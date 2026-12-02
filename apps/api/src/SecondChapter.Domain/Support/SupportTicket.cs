namespace SecondChapter.Domain.Support;

public enum TicketStatus { Open = 1, Answered = 2, Closed = 3 }

/// <summary>
/// FR-90: in-app support with a ticket number and a stated response time. A ticket that gets no staff reply by
/// its due time is escalated to a named owner.
/// </summary>
public sealed class SupportTicket
{
    public static readonly IReadOnlyList<string> Categories = ["account", "verification", "matches", "safety", "payments", "other"];

    private readonly List<TicketMessage> _messages = [];

    public Guid Id { get; private set; }
    public long Number { get; private set; }
    public Guid MemberId { get; private set; }
    public string Category { get; private set; } = default!;
    public TicketStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ResponseDueAt { get; private set; }
    public DateTimeOffset? EscalatedAt { get; private set; }
    public Guid? EscalatedTo { get; private set; }
    public IReadOnlyList<TicketMessage> Messages => _messages;

    public string Reference => $"SC-{Number:D6}";

    private SupportTicket() { }

    public static SupportTicket Open(Guid memberId, string category, string body, TimeSpan responseTime, DateTimeOffset now)
    {
        if (!Categories.Contains(category))
        {
            throw new ArgumentException("Choose a topic.", nameof(category));
        }

        var t = new SupportTicket
        {
            Id = Guid.CreateVersion7(now),
            MemberId = memberId,
            Category = category,
            Status = TicketStatus.Open,
            CreatedAt = now,
            ResponseDueAt = now + responseTime,
        };
        t.AddMessage(fromStaff: false, memberId, body, now, responseTime);
        return t;
    }

    /// <summary>A member writing again re-opens the ticket and sets a new response due time.</summary>
    public void AddMessage(bool fromStaff, Guid authorId, string body, DateTimeOffset now, TimeSpan responseTime)
    {
        var clean = string.IsNullOrWhiteSpace(body) ? throw new ArgumentException("Write a message.", nameof(body)) : body.Trim();
        if (clean.Length > 2000)
        {
            throw new ArgumentException("Keep it under 2000 characters.", nameof(body));
        }

        if (Status == TicketStatus.Closed && !fromStaff)
        {
            Status = TicketStatus.Open;
        }

        _messages.Add(TicketMessage.Create(Id, fromStaff, authorId, clean, now));
        if (fromStaff)
        {
            Status = TicketStatus.Answered;
        }
        else if (Status == TicketStatus.Answered || _messages.Count == 1)
        {
            Status = TicketStatus.Open;
            ResponseDueAt = now + responseTime;
            EscalatedAt = null;
            EscalatedTo = null;
        }
    }

    public bool NeedsEscalation(DateTimeOffset now) => Status == TicketStatus.Open && EscalatedAt is null && now > ResponseDueAt;

    public void Escalate(Guid ownerStaffId, DateTimeOffset now)
    {
        EscalatedAt = now;
        EscalatedTo = ownerStaffId;
    }

    public void Close(DateTimeOffset now) => Status = TicketStatus.Closed;
}

public sealed class TicketMessage
{
    public Guid Id { get; private set; }
    public Guid TicketId { get; private set; }
    public bool FromStaff { get; private set; }
    public Guid AuthorId { get; private set; }
    public string Body { get; private set; } = default!;
    public DateTimeOffset At { get; private set; }

    private TicketMessage() { }

    internal static TicketMessage Create(Guid ticketId, bool fromStaff, Guid authorId, string body, DateTimeOffset now) =>
        new() { Id = Guid.CreateVersion7(now), TicketId = ticketId, FromStaff = fromStaff, AuthorId = authorId, Body = body, At = now };
}
