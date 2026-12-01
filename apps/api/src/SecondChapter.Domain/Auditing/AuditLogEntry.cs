namespace SecondChapter.Domain.Auditing;

/// <summary>
/// One append-only audit record. Created once, never updated or deleted
/// (the database enforces this with a trigger as well).
/// Never put document content, phone numbers or message text in any field.
/// </summary>
public sealed class AuditLogEntry
{
    public const int MaxActorLength = 200;
    public const int MaxActionLength = 100;
    public const int MaxTargetLength = 200;
    public const int MaxDetailLength = 1000;

    public long Id { get; private set; }

    /// <summary>Who did it, e.g. "staff:{guid}", "member:{guid}", "system", or "anonymous" for failed logins.</summary>
    public string Actor { get; private set; } = default!;

    public AuditActorType ActorType { get; private set; }

    /// <summary>Stable action code, e.g. "staff.login.succeeded". See <see cref="AuditActions"/>.</summary>
    public string Action { get; private set; } = default!;

    /// <summary>What it was done to, e.g. "staff:{guid}" or "verification:{guid}". Optional.</summary>
    public string? Target { get; private set; }

    /// <summary>Short non-sensitive context such as a failure reason code. Optional.</summary>
    public string? Detail { get; private set; }

    public DateTimeOffset At { get; private set; }

    private AuditLogEntry() { }

    public static AuditLogEntry Create(
        AuditActorType actorType,
        string actor,
        string action,
        DateTimeOffset at,
        string? target = null,
        string? detail = null)
    {
        Require(actor, nameof(actor), MaxActorLength);
        Require(action, nameof(action), MaxActionLength);
        Optional(target, nameof(target), MaxTargetLength);
        Optional(detail, nameof(detail), MaxDetailLength);

        if (at.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Audit timestamps must be UTC.", nameof(at));
        }

        return new AuditLogEntry
        {
            ActorType = actorType,
            Actor = actor.Trim(),
            Action = action.Trim(),
            Target = string.IsNullOrWhiteSpace(target) ? null : target.Trim(),
            Detail = string.IsNullOrWhiteSpace(detail) ? null : detail.Trim(),
            At = at,
        };
    }

    private static void Require(string value, string name, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"{name} is required.", name);
        }

        Optional(value, name, max);
    }

    private static void Optional(string? value, string name, int max)
    {
        if (value is not null && value.Trim().Length > max)
        {
            throw new ArgumentException($"{name} must be at most {max} characters.", name);
        }
    }
}

public enum AuditActorType
{
    System = 0,
    Staff = 1,
    Member = 2,
    Anonymous = 3,
}
