namespace SecondChapter.Domain.Messaging;

/// <summary>
/// A chat message between two matches (FR-50). Chat is always free. The body is stored encrypted (spec:
/// "Body encrypted at rest"); only the two members can read it through the API. The client sends an
/// idempotency key so a retry never creates a duplicate.
/// </summary>
public sealed class Message
{
    public const int MaxLength = 2000;

    public Guid Id { get; private set; }
    public Guid MatchId { get; private set; }
    public Guid SenderId { get; private set; }
    public byte[] Body { get; private set; } = default!;
    public string ClientKey { get; private set; } = default!;
    public DateTimeOffset SentAt { get; private set; }
    public DateTimeOffset? SeenAt { get; private set; }

    /// <summary>Safety flag (investment, escort, money_request after early chat): delivered with a warning and queued for review.</summary>
    public string? Flag { get; private set; }

    private Message() { }

    public static Message Create(Guid matchId, Guid senderId, byte[] encryptedBody, string clientKey, string? flag, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        MatchId = matchId,
        SenderId = senderId,
        Body = encryptedBody,
        ClientKey = clientKey,
        Flag = flag,
        SentAt = now,
    };

    public void MarkSeen(DateTimeOffset now) => SeenAt ??= now;
}
