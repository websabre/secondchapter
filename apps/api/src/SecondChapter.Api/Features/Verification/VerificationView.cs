using SecondChapter.Domain.Verification;

namespace SecondChapter.Api.Features.Verification;

/// <summary>What the member sees about their Clear-to-Match verification. Reasons are codes the app translates.</summary>
public sealed record VerificationView(
    bool Available,
    string Status,
    string? Claim,
    string RequiredDocument,
    string IdentityCheck,
    int IdentityAttemptsLeft,
    IReadOnlyList<VerificationView.DocumentView> Documents,
    string? ReasonCode,
    string? Message,
    bool CanSubmit,
    bool CanAppeal,
    bool ClearToMatch)
{
    public sealed record DocumentView(Guid Id, string Kind, DateTimeOffset UploadedAt);

    public static string Name(VerificationStatus s) => s switch
    {
        VerificationStatus.Draft => "not_started",
        VerificationStatus.InReview => "in_review",
        VerificationStatus.InfoRequested => "info_requested",
        _ => s.ToString().ToLowerInvariant(),
    };

    public static string Name(IdentityCheckStatus s) => s switch
    {
        IdentityCheckStatus.NotStarted => "not_started",
        IdentityCheckStatus.HumanReview => "human_review",
        _ => s.ToString().ToLowerInvariant(),
    };

    public static string Name(MaritalClaim c) => c switch
    {
        MaritalClaim.LegallySeparated => "legally_separated",
        _ => c.ToString().ToLowerInvariant(),
    };

    public static bool TryParseClaim(string? value, out MaritalClaim claim)
    {
        claim = value switch
        {
            "divorced" => MaritalClaim.Divorced,
            "widowed" => MaritalClaim.Widowed,
            "legally_separated" => MaritalClaim.LegallySeparated,
            _ => 0,
        };
        return claim != 0;
    }

    public static VerificationView From(VerificationCase? c, bool available)
    {
        if (c is null)
        {
            return new(available, "not_started", null, DocumentKinds.Decree, "not_started", VerificationCase.MaxIdentityAttempts,
                [], null, null, false, false, false);
        }

        var identityReady = c.IdentityCheck is IdentityCheckStatus.Passed or IdentityCheckStatus.HumanReview;
        var hasDocument = c.LiveDocuments.Any(d => d.Kind == VerificationCase.RequiredDocumentKind(c.Claim));
        return new(
            available,
            Name(c.Status),
            Name(c.Claim),
            VerificationCase.RequiredDocumentKind(c.Claim),
            Name(c.IdentityCheck),
            Math.Max(0, VerificationCase.MaxIdentityAttempts - c.IdentityAttempts),
            c.LiveDocuments.Select(d => new DocumentView(d.Id, d.Kind, d.UploadedAt)).ToList(),
            c.ReasonCode,
            c.MessageToMember,
            available && c.MemberCanEdit && identityReady && hasDocument,
            available && c.Status == VerificationStatus.Rejected && c.HasDocumentsForReview,
            c.IsClearToMatch);
    }
}
