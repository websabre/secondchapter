namespace SecondChapter.Domain.Ops;

/// <summary>
/// M9 analytics funnel: one counter per India day and event. No member id, phone, city or content is stored,
/// so there is nothing personal to delete and nothing to leak. "First" events are decided at the moment they
/// happen from the member's own data (e.g. first match = this is their only match).
/// </summary>
public sealed class FunnelDay
{
    public DateOnly Day { get; private set; }
    public string Event { get; private set; } = default!;
    public int Count { get; private set; }

    private FunnelDay() { }
}

public static class FunnelEvents
{
    public const string WaitlistJoined = "waitlist_joined";
    public const string SignedUp = "signed_up";
    public const string VerificationSubmitted = "verification_submitted";
    public const string Verified = "verified";
    public const string FirstMatch = "first_match";
    public const string FirstMessage = "first_message";
    public const string FirstPayment = "first_payment";

    /// <summary>In funnel order.</summary>
    public static readonly IReadOnlyList<string> All = [WaitlistJoined, SignedUp, VerificationSubmitted, Verified, FirstMatch, FirstMessage, FirstPayment];
}

/// <summary>M9 daily health report: numbers only, stored for the console and sent to the alert channel.</summary>
public sealed class HealthReport
{
    public DateOnly Day { get; private set; }
    public string Json { get; private set; } = default!;
    public DateTimeOffset CreatedAt { get; private set; }

    private HealthReport() { }

    public static HealthReport Create(DateOnly day, string json, DateTimeOffset now) => new() { Day = day, Json = json, CreatedAt = now };

    public void Replace(string json, DateTimeOffset now)
    {
        Json = json;
        CreatedAt = now;
    }
}

/// <summary>In-app feedback (M9). The member id is kept only when the member asks to be contacted.</summary>
public sealed class Feedback
{
    public static readonly IReadOnlyList<string> Contexts = ["general", "after_first_match", "after_payment"];

    public Guid Id { get; private set; }
    public Guid? MemberId { get; private set; }
    public int Rating { get; private set; }
    public string? Text { get; private set; }
    public string Context { get; private set; } = default!;
    public DateTimeOffset CreatedAt { get; private set; }

    private Feedback() { }

    public static Feedback Create(Guid memberId, int rating, string? text, string context, bool contactMe, DateTimeOffset now)
    {
        if (rating is < 1 or > 5)
        {
            throw new ArgumentException("Rating is 1 to 5.", nameof(rating));
        }

        if (!Contexts.Contains(context))
        {
            throw new ArgumentException("Unknown context.", nameof(context));
        }

        text = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (text is { Length: > 1000 })
        {
            throw new ArgumentException("Up to 1000 characters.", nameof(text));
        }

        return new Feedback
        {
            Id = Guid.CreateVersion7(now),
            MemberId = contactMe ? memberId : null,
            Rating = rating,
            Text = text,
            Context = context,
            CreatedAt = now,
        };
    }
}

/// <summary>When the member last answered or dismissed the feedback prompt (so it never nags).</summary>
public sealed class FeedbackPromptState
{
    public Guid MemberId { get; private set; }
    public DateTimeOffset LastAt { get; private set; }

    private FeedbackPromptState() { }

    public static FeedbackPromptState Create(Guid memberId, DateTimeOffset now) => new() { MemberId = memberId, LastAt = now };

    public void Touch(DateTimeOffset now) => LastAt = now;
}
