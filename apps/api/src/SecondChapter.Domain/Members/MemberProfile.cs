namespace SecondChapter.Domain.Members;

/// <summary>
/// Identity fields set only by the member (FR-02): name, gender and date of birth. Never inferred or
/// auto-filled. Every change is audited (field names only, never values) and, once the member is verified,
/// triggers a re-check (M3). The rest of the profile and the Chapter Card arrive in M4.
/// </summary>
public sealed class MemberProfile
{
    public const int MinimumAge = 18;
    public const int MaxNameLength = 80;

    public Guid MemberId { get; private set; }
    public string? Name { get; private set; }
    public Gender? Gender { get; private set; }
    public DateOnly? DateOfBirth { get; private set; }
    public DateTimeOffset? IdentityUpdatedAt { get; private set; }

    /// <summary>Revealed only at rung 3 (with the phone). Identity data: changes are audited and re-checked.</summary>
    public string? FamilyName { get; private set; }

    public string? CityCode { get; private set; }
    public string[] Languages { get; private set; } = [];

    /// <summary>Optional, used only as a filter and shown only on the full Chapter Card. Never required.</summary>
    public string? Community { get; private set; }

    public bool HasDetails => CityCode is not null && Languages.Length > 0;

    /// <summary>Sets where the member lives and what they speak. Returns true when the family name changed.</summary>
    public bool SetDetails(string? familyName, string cityCode, IEnumerable<string> languages, string? community, DateTimeOffset now)
    {
        if (Profiles.Cities.Find(cityCode) is null)
        {
            throw new ArgumentException("Choose a city from the list.", nameof(cityCode));
        }

        var langs = languages.Distinct().ToArray();
        if (langs.Length == 0 || langs.Any(l => !Profiles.Cities.Languages.Contains(l)))
        {
            throw new ArgumentException("Choose at least one language.", nameof(languages));
        }

        var family = familyName is null ? null : NormalizeName(familyName);
        if (familyName is not null && !string.IsNullOrWhiteSpace(familyName) && family is null)
        {
            throw new ArgumentException("Family name must be up to 80 characters.", nameof(familyName));
        }

        var cleanCommunity = string.IsNullOrWhiteSpace(community) ? null : community.Trim().ToLowerInvariant();
        if (cleanCommunity is { Length: > 40 })
        {
            throw new ArgumentException("Keep community to 40 characters.", nameof(community));
        }

        var familyChanged = FamilyName != family;
        FamilyName = family;
        CityCode = cityCode;
        Languages = langs;
        Community = cleanCommunity;
        if (familyChanged)
        {
            IdentityUpdatedAt = now;
        }

        return familyChanged;
    }

    private MemberProfile() { }

    internal static MemberProfile Empty(Guid memberId) => new() { MemberId = memberId };

    public bool HasIdentity => Name is not null && Gender is not null && DateOfBirth is not null;

    /// <summary>
    /// Sets or changes identity fields. Returns the names of the fields that changed (empty if none).
    /// Throws <see cref="UnderageException"/> when the date of birth makes the member younger than 18 on
    /// <paramref name="today"/> (India time), and <see cref="ArgumentException"/> for invalid input.
    /// </summary>
    public IReadOnlyList<string> SetIdentity(string name, Gender gender, DateOnly dateOfBirth, DateOnly today, DateTimeOffset now)
    {
        var cleanName = NormalizeName(name) ?? throw new ArgumentException("Name must be 1 to 80 characters.", nameof(name));
        if (!Enum.IsDefined(gender))
        {
            throw new ArgumentException("Unknown gender.", nameof(gender));
        }

        if (dateOfBirth > today || dateOfBirth < today.AddYears(-120))
        {
            throw new ArgumentException("Date of birth is not plausible.", nameof(dateOfBirth));
        }

        if (AgeOn(dateOfBirth, today) < MinimumAge)
        {
            throw new UnderageException();
        }

        var changed = new List<string>();
        if (Name != cleanName)
        {
            changed.Add("name");
        }

        if (Gender != gender)
        {
            changed.Add("gender");
        }

        if (DateOfBirth != dateOfBirth)
        {
            changed.Add("date_of_birth");
        }

        if (changed.Count > 0)
        {
            Name = cleanName;
            Gender = gender;
            DateOfBirth = dateOfBirth;
            IdentityUpdatedAt = now;
        }

        return changed;
    }

    /// <summary>
    /// Completed years. Compares month and day directly, so someone born on 29 February turns a year older on
    /// 1 March in non-leap years: the stricter reading for an age gate.
    /// </summary>
    public static int AgeOn(DateOnly dateOfBirth, DateOnly today)
    {
        var age = today.Year - dateOfBirth.Year;
        if (today.Month < dateOfBirth.Month || (today.Month == dateOfBirth.Month && today.Day < dateOfBirth.Day))
        {
            age--;
        }

        return age;
    }

    /// <summary>Today's date in India, where age is counted for the 18+ rule.</summary>
    public static DateOnly TodayInIndia(DateTimeOffset now) =>
        DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(5.5)).DateTime);

    public static string? NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var clean = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return clean.Length > MaxNameLength || clean.Any(char.IsControl) ? null : clean;
    }
}

/// <summary>The date of birth given makes the member younger than 18. Sign-up is blocked.</summary>
public sealed class UnderageException() : Exception("Members must be 18 or older.");
