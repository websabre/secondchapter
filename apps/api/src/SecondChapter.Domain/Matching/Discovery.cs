using SecondChapter.Domain.Profiles;

namespace SecondChapter.Domain.Matching;

public enum ChildrenFilter { Any = 0, NoChildren = 1, HasChildren = 2 }

/// <summary>FR-30 strict filters. Results always stay in the state of the search city.</summary>
public sealed class SearchFilter
{
    public static readonly IReadOnlyList<int> Radii = [25, 50, 100, 200];

    public Guid MemberId { get; private set; }
    public string CityCode { get; private set; } = default!;
    public int RadiusKm { get; private set; }
    public int AgeMin { get; private set; }
    public int AgeMax { get; private set; }
    public string[] Languages { get; private set; } = [];
    public ChildrenFilter Children { get; private set; }
    public string? Community { get; private set; }

    /// <summary>When the member saved their own filters. Defaults are not a choice, so other people's
    /// searches only have to fit filters the member actually chose (mutual filtering).</summary>
    public DateTimeOffset? ChosenAt { get; private set; }

    private SearchFilter() { }

    public static SearchFilter Default(Guid memberId, string cityCode, int ownAge) => new()
    {
        MemberId = memberId,
        CityCode = cityCode,
        RadiusKm = 50,
        AgeMin = Math.Max(18, ownAge - 10),
        AgeMax = Math.Min(80, ownAge + 10),
    };

    public void Set(string cityCode, int radiusKm, int ageMin, int ageMax, IEnumerable<string>? languages, ChildrenFilter children, string? community,
        DateTimeOffset? now = null)
    {
        if (Cities.Find(cityCode) is null) throw new ArgumentException("Choose a city from the list.", nameof(cityCode));
        if (!Radii.Contains(radiusKm)) throw new ArgumentException("Choose 25, 50, 100 or 200 km.", nameof(radiusKm));
        if (ageMin < 18 || ageMax > 80 || ageMin > ageMax) throw new ArgumentException("Choose an age band between 18 and 80.");
        var langs = (languages ?? []).Distinct().ToArray();
        if (langs.Any(l => !Cities.Languages.Contains(l))) throw new ArgumentException("Unknown language.", nameof(languages));
        if (!Enum.IsDefined(children)) throw new ArgumentException("Unknown children filter.", nameof(children));

        CityCode = cityCode;
        RadiusKm = radiusKm;
        AgeMin = ageMin;
        AgeMax = ageMax;
        Languages = langs;
        Children = children;
        Community = string.IsNullOrWhiteSpace(community) ? null : community.Trim().ToLowerInvariant();
        ChosenAt = now ?? DateTimeOffset.UtcNow;
    }

    /// <summary>Cities a search may return: same state as the search city and within the radius.</summary>
    public IReadOnlyList<string> AllowedCityCodes()
    {
        var from = Cities.Find(CityCode)!;
        return Cities.All.Where(c => c.State == from.State && Cities.DistanceKm(from, c) <= RadiusKm).Select(c => c.Code).ToList();
    }

    /// <summary>Does a person with these facts fit this filter?</summary>
    public bool Accepts(string? cityCode, int age, IEnumerable<string> languages, int? children, string? community) =>
        cityCode is not null && AllowedCityCodes().Contains(cityCode)
        && age >= AgeMin && age <= AgeMax
        && (Languages.Length == 0 || languages.Intersect(Languages).Any())
        && Children switch
        {
            ChildrenFilter.NoChildren => children == 0,
            ChildrenFilter.HasChildren => children > 0,
            _ => true,
        }
        && (Community is null || string.Equals(Community, community, StringComparison.Ordinal));
}

/// <summary>One curated suggestion for a member on a given India date (FR-30). Re-checked whenever it is read.</summary>
public sealed class DailyMatch
{
    public const int PerDay = 10;

    public Guid MemberId { get; private set; }
    public DateOnly Date { get; private set; }
    public Guid CandidateId { get; private set; }
    public int Rank { get; private set; }

    private DailyMatch() { }

    public static DailyMatch Create(Guid memberId, DateOnly date, Guid candidateId, int rank) =>
        new() { MemberId = memberId, Date = date, CandidateId = candidateId, Rank = rank };
}

/// <summary>"Not for me": hides the person from the member's suggestions for 90 days.</summary>
public sealed class Pass
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(90);

    public Guid MemberId { get; private set; }
    public Guid TargetId { get; private set; }
    public DateTimeOffset At { get; private set; }

    private Pass() { }

    public static Pass Create(Guid member, Guid target, DateTimeOffset now) => new() { MemberId = member, TargetId = target, At = now };
}

/// <summary>Block: neither member sees the other anywhere again (FR-60, available everywhere).</summary>
public sealed class Block
{
    public Guid BlockerId { get; private set; }
    public Guid BlockedId { get; private set; }
    public DateTimeOffset At { get; private set; }

    private Block() { }

    public static Block Create(Guid blocker, Guid blocked, DateTimeOffset now) =>
        blocker == blocked ? throw new ArgumentException("Cannot block yourself.") : new() { BlockerId = blocker, BlockedId = blocked, At = now };
}

/// <summary>Reply rate (FR-31): share of likes and number requests received at least 7 days ago that got an answer.</summary>
public static class ReplyRate
{
    public const int MinimumReceived = 3;

    /// <returns>Percent 0-100, or null when there are too few to say (shown as "new").</returns>
    public static int? Percent(int answered, int received) =>
        received < MinimumReceived ? null : (int)Math.Round(100.0 * answered / received);
}
