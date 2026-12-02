using SecondChapter.Domain.Common;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Profiles;

namespace SecondChapter.Api.Features.Profile;

/// <summary>
/// What one member may see of another at a given open rung (FR-40, FR-20). The only place that decides
/// visibility, so the discovery card, match profile and the member's own preview cannot disagree.
/// </summary>
public static class ProfileProjection
{
    public sealed record CardField(string Field, string? Value, string[]? Values);

    public sealed record PhotoRef(Guid Id, string Variant);

    public sealed record ProfileCard(
        Guid MemberId, string FirstName, int? Age, string? City, string? State, string[] Languages, bool Verified, int OpenRung,
        IReadOnlyList<CardField> Fields, IReadOnlyList<PhotoRef> Photos, string? FamilyName, string? Phone, string? Community,
        DateTimeOffset? LastActiveAt, int? ReplyRatePercent);

    public static ProfileCard For(Member m, ChapterCard? card, IEnumerable<Photo> photos, bool verified, int openRung,
        DateOnly today, DateTimeOffset? lastActiveAt = null, int? replyRate = null)
    {
        var p = m.Profile;
        var city = Cities.Find(p.CityCode);
        var fields = new List<CardField>();
        if (card is not null)
        {
            void Add(string field, string? value, string[]? values = null)
            {
                if ((value is not null || values is { Length: > 0 }) && card.Visible(field, openRung))
                {
                    fields.Add(new CardField(field, value, values));
                }
            }

            Add(CardFields.MaritalStatus, Snake(card.MaritalStatus));
            Add(CardFields.Children, card.Children?.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Add(CardFields.ChildrenLiveWith, Snake(card.ChildrenLiveWith));
            Add(CardFields.LivingArrangement, Snake(card.LivingArrangement));
            Add(CardFields.Obligations, Snake(card.Obligations));
            Add(CardFields.Relocation, Snake(card.Relocation));
            Add(CardFields.NonNegotiables, null, card.NonNegotiables);
            Add(CardFields.OneLine, card.OneLineStatus == ModerationStatus.Approved ? card.OneLine : null);
        }

        // Only approved photos, never on the card itself: blurred from rung 1, clear from rung 2.
        var photoRefs = openRung < Rungs.BlurredPhoto
            ? []
            : photos.Where(x => x.Status == ModerationStatus.Approved).OrderBy(x => x.Position)
                .Select(x => new PhotoRef(x.Id, openRung >= Rungs.ClearPhoto ? "clear" : "blurred")).ToList();

        PhoneNumber.TryParse(m.Phone, out var phone);
        return new ProfileCard(
            m.Id, p.Name ?? string.Empty, p.DateOfBirth is { } dob ? MemberProfile.AgeOn(dob, today) : null,
            city?.Name, city?.State, p.Languages, verified, openRung, fields, photoRefs,
            openRung >= Rungs.NameAndPhone ? p.FamilyName : null,
            openRung >= Rungs.NameAndPhone ? phone.Formatted : null,
            openRung >= Rungs.FullCard ? p.Community : null,
            lastActiveAt, replyRate);
    }

    /// <summary>Under10k → under_10k, WithOtherParent → with_other_parent.</summary>
    public static string? Snake<T>(T? value) where T : struct, Enum =>
        value is null ? null : System.Text.RegularExpressions.Regex.Replace(value.Value.ToString(), "(?<=[a-z])(?=[A-Z0-9])|(?<=[0-9])(?=[A-Z])", "_").ToLowerInvariant();

    public static string Snake<T>(T value) where T : struct, Enum => Snake((T?)value)!;

    /// <summary>under_10k → Under10k (case and underscores ignored). Null when missing or unknown.</summary>
    public static T? Parse<T>(string? value) where T : struct, Enum =>
        value is not null && Enum.TryParse<T>(value.Replace("_", string.Empty, StringComparison.Ordinal), ignoreCase: true, out var r) && Enum.IsDefined(r) ? r : null;
}
