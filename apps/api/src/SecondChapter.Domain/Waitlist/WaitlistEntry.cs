using SecondChapter.Domain.Common;

namespace SecondChapter.Domain.Waitlist;

public enum WaitlistCity
{
    Hyderabad = 1,
    Visakhapatnam = 2,
    Other = 99,
}

/// <summary>
/// A Phase 0 waitlist sign-up from the promo site. Stores the exact consent text the person saw.
/// Used only to contact them about joining (purpose limit in the consent text).
/// </summary>
public sealed class WaitlistEntry
{
    public const int MaxNameLength = 80;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = default!;
    public string Phone { get; private set; } = default!;
    public WaitlistCity City { get; private set; }
    public string Language { get; private set; } = default!;
    public string ConsentPurpose { get; private set; } = default!;
    public int ConsentVersion { get; private set; }
    public string ConsentText { get; private set; } = default!;
    public DateTimeOffset CreatedAt { get; private set; }

    private WaitlistEntry() { }

    public static WaitlistEntry Create(
        string name, PhoneNumber phone, WaitlistCity city, string language,
        string consentPurpose, int consentVersion, string consentText, DateTimeOffset now)
    {
        var cleanName = NormalizeName(name)
            ?? throw new ArgumentException("Name must be 1 to 80 characters.", nameof(name));
        if (!Enum.IsDefined(city))
        {
            throw new ArgumentException("Unknown city.", nameof(city));
        }

        if (string.IsNullOrWhiteSpace(consentText))
        {
            throw new ArgumentException("Consent text is required.", nameof(consentText));
        }

        return new WaitlistEntry
        {
            Id = Guid.CreateVersion7(now),
            Name = cleanName,
            Phone = phone.E164,
            City = city,
            Language = language,
            ConsentPurpose = consentPurpose,
            ConsentVersion = consentVersion,
            ConsentText = consentText,
            CreatedAt = now,
        };
    }

    /// <summary>Trims, collapses inner whitespace, rejects control characters. Null if invalid.</summary>
    public static string? NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var parts = name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var clean = string.Join(' ', parts);
        if (clean.Length > MaxNameLength || clean.Any(char.IsControl))
        {
            return null;
        }

        return clean;
    }
}
