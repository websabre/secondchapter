using SecondChapter.Domain.Common;

namespace SecondChapter.Domain.Members;

public enum MemberStatus
{
    Active = 1,
    Paused = 2,
    PendingDeletion = 3,
    Suspended = 4,   // after a report (FR-60): cannot sign in, hidden everywhere
}

/// <summary>Gender is set only by the member (FR-02). TODO(owner): confirm the options (docs/open-questions.md).</summary>
public enum Gender
{
    Woman = 1,
    Man = 2,
}

/// <summary>
/// A member account. The phone number is the identity: one person, one account. Members never have passwords.
/// Deleted members are removed entirely (delete means deleted); only an audit record with the random id stays.
/// </summary>
public sealed class Member
{
    public static readonly IReadOnlyList<string> Languages = ["en", "te"];

    public Guid Id { get; private set; }
    public string Phone { get; private set; } = default!;
    public MemberStatus Status { get; private set; }
    public string Language { get; private set; } = "en";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastActiveAt { get; private set; }
    public DateTimeOffset? DeletionRequestedAt { get; private set; }

    public MemberProfile Profile { get; private set; } = default!;

    private Member() { }

    public static Member Create(PhoneNumber phone, string language, DateTimeOffset now)
    {
        var id = Guid.CreateVersion7(now);
        return new Member
        {
            Id = id,
            Phone = phone.E164,
            Status = MemberStatus.Active,
            Language = NormalizeLanguage(language),
            CreatedAt = now,
            LastActiveAt = now,
            Profile = MemberProfile.Empty(id),
        };
    }

    public bool CanSignIn => Status is MemberStatus.Active or MemberStatus.Paused;

    public void SetLanguage(string language) => Language = NormalizeLanguage(language);

    /// <summary>Recorded at most once an hour by the API to keep writes low.</summary>
    public void Touch(DateTimeOffset now)
    {
        if (now - LastActiveAt >= TimeSpan.FromHours(1))
        {
            LastActiveAt = now;
        }
    }

    public void Suspend() => Status = MemberStatus.Suspended;

    /// <summary>Pause (FR-70): hidden from everyone's suggestions and sends nothing new; matches and chat stay.</summary>
    public bool Pause()
    {
        if (Status != MemberStatus.Active)
        {
            return false;
        }

        Status = MemberStatus.Paused;
        return true;
    }

    public bool Resume(DateTimeOffset now)
    {
        if (Status != MemberStatus.Paused)
        {
            return false;
        }

        Status = MemberStatus.Active;
        LastActiveAt = now;
        return true;
    }

    public void RequestDeletion(DateTimeOffset now)
    {
        if (Status == MemberStatus.PendingDeletion)
        {
            return;
        }

        Status = MemberStatus.PendingDeletion;
        DeletionRequestedAt = now;
    }

    public static string NormalizeLanguage(string? language) => language is "te" ? "te" : "en";
}
