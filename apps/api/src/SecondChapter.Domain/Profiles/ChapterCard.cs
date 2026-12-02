namespace SecondChapter.Domain.Profiles;

public enum MaritalStatus { Divorced = 1, Widowed = 2, LegallySeparated = 3 }
public enum ChildrenLiveWith { WithMe = 1, WithOtherParent = 2, Shared = 3, GrownUp = 4 }
public enum LivingArrangement { Alone = 1, WithChildren = 2, WithParents = 3, WithFamily = 4, Other = 5 }
public enum MonthlyObligations { None = 1, Under10k = 2, From10kTo25k = 3, From25kTo50k = 4, Over50k = 5 }
public enum Relocation { Willing = 1, WithinState = 2, NotWilling = 3 }
public enum ModerationStatus { Pending = 1, Approved = 2, Rejected = 3, Appealed = 4 }

/// <summary>Reveal Ladder rungs (FR-40). 0 = shown on the discovery card; 4 = full Chapter Card.</summary>
public static class Rungs
{
    public const int Card = 0;
    public const int BlurredPhoto = 1;
    public const int ClearPhoto = 2;
    public const int NameAndPhone = 3;
    public const int FullCard = 4;
}

/// <summary>Chapter Card field names, as the API and app use them.</summary>
public static class CardFields
{
    public const string MaritalStatus = "marital_status";
    public const string Children = "children";
    public const string ChildrenLiveWith = "children_live_with";
    public const string LivingArrangement = "living_arrangement";
    public const string Obligations = "obligations";
    public const string Relocation = "relocation";
    public const string NonNegotiables = "non_negotiables";
    public const string OneLine = "one_line";

    public static readonly IReadOnlyList<string> All =
        [MaritalStatus, Children, ChildrenLiveWith, LivingArrangement, Obligations, Relocation, NonNegotiables, OneLine];

    /// <summary>Defaults: the basics on the card; custody, living, money and non-negotiables only on the full card.</summary>
    public static readonly IReadOnlyDictionary<string, int> DefaultRungs = new Dictionary<string, int>
    {
        [MaritalStatus] = Rungs.Card,
        [Children] = Rungs.Card,
        [ChildrenLiveWith] = Rungs.FullCard,
        [LivingArrangement] = Rungs.FullCard,
        [Obligations] = Rungs.FullCard,
        [Relocation] = Rungs.Card,
        [NonNegotiables] = Rungs.FullCard,
        [OneLine] = Rungs.Card,
    };
}

public static class NonNegotiableCodes
{
    public static readonly IReadOnlyList<string> All =
    [
        "accepts_my_children", "no_more_children", "wants_children", "no_smoking", "no_drinking",
        "vegetarian", "same_city", "lives_with_my_parents",
    ];
}

/// <summary>
/// The structured second-marriage profile (FR-20). Required fields are enforced; each field has a reveal rung
/// the member chooses, so sensitive details stay hidden until that rung is open between two matches.
/// The one free-text line is moderated (FR-61).
/// </summary>
public sealed class ChapterCard
{
    public const int MaxOneLine = 140;

    public Guid MemberId { get; private set; }
    public MaritalStatus? MaritalStatus { get; private set; }
    public int? Children { get; private set; }               // 0, 1, 2, 3 (= 3 or more)
    public ChildrenLiveWith? ChildrenLiveWith { get; private set; }
    public LivingArrangement? LivingArrangement { get; private set; }
    public MonthlyObligations? Obligations { get; private set; }
    public Relocation? Relocation { get; private set; }
    public string[] NonNegotiables { get; private set; } = [];
    public string? OneLine { get; private set; }
    public ModerationStatus? OneLineStatus { get; private set; }
    public string? OneLineReason { get; private set; }
    public string? OneLineAppeal { get; private set; }
    public Dictionary<string, int> Rungs { get; private set; } = new(CardFields.DefaultRungs);
    public DateTimeOffset UpdatedAt { get; private set; }

    private ChapterCard() { }

    public static ChapterCard Empty(Guid memberId, DateTimeOffset now) => new() { MemberId = memberId, UpdatedAt = now };

    public IReadOnlyList<string> Missing()
    {
        var missing = new List<string>();
        if (MaritalStatus is null) missing.Add(CardFields.MaritalStatus);
        if (Children is null) missing.Add(CardFields.Children);
        if (Children > 0 && ChildrenLiveWith is null) missing.Add(CardFields.ChildrenLiveWith);
        if (LivingArrangement is null) missing.Add(CardFields.LivingArrangement);
        if (Relocation is null) missing.Add(CardFields.Relocation);
        return missing;
    }

    public bool IsComplete => Missing().Count == 0;

    public void Set(MaritalStatus status, int children, ChildrenLiveWith? liveWith, LivingArrangement living,
        MonthlyObligations? obligations, Relocation relocation, IEnumerable<string>? nonNegotiables, DateTimeOffset now)
    {
        if (!Enum.IsDefined(status) || !Enum.IsDefined(living) || !Enum.IsDefined(relocation))
        {
            throw new ArgumentException("Choose an option for each required question.");
        }

        if (children is < 0 or > 3)
        {
            throw new ArgumentException("Children must be 0, 1, 2 or 3 (3 or more).", nameof(children));
        }

        if (children > 0 && (liveWith is null || !Enum.IsDefined(liveWith.Value)))
        {
            throw new ArgumentException("Say who the children live with.", nameof(liveWith));
        }

        if (obligations is not null && !Enum.IsDefined(obligations.Value))
        {
            throw new ArgumentException("Unknown obligations range.", nameof(obligations));
        }

        var picks = (nonNegotiables ?? []).Distinct().ToArray();
        if (picks.Any(p => !NonNegotiableCodes.All.Contains(p)) || picks.Length > 5)
        {
            throw new ArgumentException("Choose up to 5 items from the list.", nameof(nonNegotiables));
        }

        MaritalStatus = status;
        Children = children;
        ChildrenLiveWith = children > 0 ? liveWith : null;
        LivingArrangement = living;
        Obligations = obligations;
        Relocation = relocation;
        NonNegotiables = picks;
        UpdatedAt = now;
    }

    /// <summary>Sets the line; automatic checks reject contact details at once (with a reason), otherwise it is published.</summary>
    public void SetOneLine(string? text, DateTimeOffset now)
    {
        var clean = string.IsNullOrWhiteSpace(text) ? null : string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (clean is { Length: > MaxOneLine })
        {
            throw new ArgumentException($"Keep it to {MaxOneLine} characters.", nameof(text));
        }

        OneLine = clean;
        OneLineAppeal = null;
        if (clean is null)
        {
            OneLineStatus = null;
            OneLineReason = null;
        }
        else if (Safety.ContentRules.Check(clean) is { } reason)
        {
            OneLineStatus = ModerationStatus.Rejected;
            OneLineReason = reason;
        }
        else
        {
            OneLineStatus = ModerationStatus.Approved;
            OneLineReason = null;
        }

        UpdatedAt = now;
    }

    public void AppealOneLine(string? note, DateTimeOffset now)
    {
        if (OneLineStatus != ModerationStatus.Rejected)
        {
            throw new InvalidOperationException("Only a rejected line can be appealed.");
        }

        OneLineStatus = ModerationStatus.Appealed;
        OneLineAppeal = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, 500)];
        UpdatedAt = now;
    }

    public void DecideOneLine(bool approve, string? reason, DateTimeOffset now)
    {
        if (OneLineStatus is not (ModerationStatus.Appealed or ModerationStatus.Pending))
        {
            throw new InvalidOperationException("Nothing to decide.");
        }

        OneLineStatus = approve ? ModerationStatus.Approved : ModerationStatus.Rejected;
        OneLineReason = approve ? null : reason ?? ModerationReasons.Inappropriate;
        UpdatedAt = now;
    }

    public void SetRung(string field, int rung, DateTimeOffset now)
    {
        if (!CardFields.All.Contains(field) || rung is < 0 or > 4)
        {
            throw new ArgumentException("Unknown field or rung.");
        }

        if (field == CardFields.MaritalStatus && rung != SecondChapter.Domain.Profiles.Rungs.Card)
        {
            throw new ArgumentException("Marital status is always on the card: it is what you are verified for.");
        }

        Rungs[field] = rung;
        UpdatedAt = now;
    }

    public int RungOf(string field) => Rungs.TryGetValue(field, out var r) ? r : CardFields.DefaultRungs[field];

    /// <summary>True when someone with <paramref name="openRung"/> open may see the field.</summary>
    public bool Visible(string field, int openRung) => openRung >= SecondChapter.Domain.Profiles.Rungs.FullCard || RungOf(field) <= openRung;
}

public static class ModerationReasons
{
    public const string ContactDetails = "contact_details";
    public const string Inappropriate = "inappropriate";
    public const string NoClearFace = "no_clear_face";
    public const string NotYou = "not_you";
    public const string LowQuality = "low_quality";
    public const string GroupPhoto = "group_photo";

    public static readonly IReadOnlyList<string> Photo = [NoClearFace, NotYou, GroupPhoto, LowQuality, ContactDetails, Inappropriate];
    public static readonly IReadOnlyList<string> Text = [ContactDetails, Inappropriate];
}
