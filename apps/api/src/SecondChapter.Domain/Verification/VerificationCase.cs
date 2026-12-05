namespace SecondChapter.Domain.Verification;

/// <summary>What the member says about their marital status; decides the document needed.</summary>
public enum MaritalClaim
{
    Divorced = 1,          // divorce decree
    Widowed = 2,           // death certificate of the spouse
    LegallySeparated = 3,  // decree of judicial separation
}

/// <summary>
/// Clear-to-Match states. Spec: not started → submitted → in review → approved | rejected; rejected → appealed
/// → in review; approved → revoked (report, expiry or identity change). "Not started" is the absence of a case.
/// InfoRequested is added so "request more info" has a state: the member uploads again, then it is submitted.
/// </summary>
public enum VerificationStatus
{
    Draft = 0,           // started: consent given, ID check and/or document still to do
    Submitted = 1,
    InReview = 2,
    InfoRequested = 3,
    Approved = 4,
    Rejected = 5,
    Appealed = 6,
    Revoked = 7,
}

public enum IdentityCheckStatus
{
    NotStarted = 0,
    Passed = 1,
    Failed = 2,
    HumanReview = 3,     // selfie check failed and the member asked a person to check instead (FR-10)
}

/// <summary>Stable reason codes shown to the member, with a fix-or-appeal path ("reasons, not silence").</summary>
public static class RejectionReasons
{
    public const string DocumentUnreadable = "document_unreadable";
    public const string DocumentNotAccepted = "document_not_accepted";
    public const string NameMismatch = "name_mismatch";
    public const string StatusNotShown = "status_not_shown";
    public const string IdentityNotConfirmed = "identity_not_confirmed";
    public const string SuspectedForgery = "suspected_forgery";

    public static readonly IReadOnlyList<string> All =
        [DocumentUnreadable, DocumentNotAccepted, NameMismatch, StatusNotShown, IdentityNotConfirmed, SuspectedForgery];
}

public static class RevocationReasons
{
    public const string Report = "report";
    public const string Expired = "expired";
    public const string IdentityChanged = "identity_changed";
    public const string AdminDecision = "admin_decision";

    public static readonly IReadOnlyList<string> All = [Report, Expired, IdentityChanged, AdminDecision];
}

public sealed class VerificationTransitionException(string message) : InvalidOperationException(message);

/// <summary>
/// One member's Clear-to-Match verification. A human reviewer always makes the decision; providers and OCR
/// only assist. Documents are deleted after review; this record (outcome and reasons) stays.
/// </summary>
public sealed class VerificationCase
{
    public const int MaxIdentityAttempts = 3;
    public const int MaxNoteLength = 500;

    private readonly List<VerificationDocument> _documents = [];

    public Guid Id { get; private set; }
    public Guid MemberId { get; private set; }
    public MaritalClaim Claim { get; private set; }
    public VerificationStatus Status { get; private set; }
    public IdentityCheckStatus IdentityCheck { get; private set; }
    public int IdentityAttempts { get; private set; }
    public string? IdentitySessionId { get; private set; }
    public Guid? ReviewerId { get; private set; }
    public string? ReasonCode { get; private set; }
    public string? MessageToMember { get; private set; }
    public string? AppealNote { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Optimistic concurrency: two reviewers cannot decide the same case at once.</summary>
    public uint Version { get; private set; }

    public IReadOnlyList<VerificationDocument> Documents => _documents;

    private VerificationCase() { }

    public static VerificationCase Start(Guid memberId, MaritalClaim claim, DateTimeOffset now)
    {
        if (!Enum.IsDefined(claim))
        {
            throw new ArgumentException("Unknown marital claim.", nameof(claim));
        }

        return new VerificationCase
        {
            Id = Guid.CreateVersion7(now),
            MemberId = memberId,
            Claim = claim,
            Status = VerificationStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>The member may see matches and be seen (FR-14).</summary>
    public bool IsClearToMatch => Status == VerificationStatus.Approved;

    public bool MemberCanEdit => Status is VerificationStatus.Draft or VerificationStatus.InfoRequested or VerificationStatus.Revoked;

    public static string RequiredDocumentKind(MaritalClaim claim) => claim switch
    {
        MaritalClaim.Widowed => DocumentKinds.DeathCertificate,
        _ => DocumentKinds.Decree,
    };

    public void ChangeClaim(MaritalClaim claim, DateTimeOffset now)
    {
        RequireMemberCanEdit();
        Claim = Enum.IsDefined(claim) ? claim : throw new ArgumentException("Unknown marital claim.", nameof(claim));
        UpdatedAt = now;
    }

    public void StartIdentityCheck(string sessionId, DateTimeOffset now)
    {
        RequireMemberCanEdit();
        if (IdentityCheck == IdentityCheckStatus.Passed)
        {
            throw new VerificationTransitionException("Identity check already passed.");
        }

        if (IdentityAttempts >= MaxIdentityAttempts)
        {
            throw new VerificationTransitionException("No identity attempts left; ask for a human check.");
        }

        IdentitySessionId = sessionId;
        UpdatedAt = now;
    }

    public void RecordIdentityResult(bool passed, DateTimeOffset now)
    {
        RequireMemberCanEdit();
        IdentityAttempts++;
        IdentityCheck = passed ? IdentityCheckStatus.Passed : IdentityCheckStatus.Failed;
        IdentitySessionId = null;
        UpdatedAt = now;
    }

    /// <summary>FR-10: after a failed selfie check the member can ask a person to compare their ID and selfie.</summary>
    public void RequestHumanIdentityReview(DateTimeOffset now)
    {
        RequireMemberCanEdit();
        if (IdentityCheck != IdentityCheckStatus.Failed)
        {
            throw new VerificationTransitionException("Human review is offered after a failed selfie check.");
        }

        IdentityCheck = IdentityCheckStatus.HumanReview;
        UpdatedAt = now;
    }

    /// <summary>Adds a document. Returns earlier documents of the same kind, which the caller deletes from storage.</summary>
    public IReadOnlyList<VerificationDocument> AddDocument(VerificationDocument document, DateTimeOffset now)
    {
        // After a rejection the old files are gone (deleted at decision), so an appeal brings a fresh copy.
        if (Status != VerificationStatus.Rejected)
        {
            RequireMemberCanEdit();
        }

        var replaced = _documents.Where(d => d.Kind == document.Kind && d.DeletedAt is null).ToList();
        replaced.ForEach(d => d.MarkForDeletion(now));
        _documents.Add(document);
        UpdatedAt = now;
        return replaced;
    }

    public IEnumerable<VerificationDocument> LiveDocuments => _documents.Where(d => d.DeletedAt is null && !d.PendingDeletion);

    /// <summary>What a reviewer needs: the status document, plus the ID photo and selfie when identity goes to a person.</summary>
    public bool HasDocumentsForReview =>
        LiveDocuments.Any(d => d.Kind == RequiredDocumentKind(Claim))
        && (IdentityCheck != IdentityCheckStatus.HumanReview
            || (LiveDocuments.Any(d => d.Kind == DocumentKinds.IdPhoto) && LiveDocuments.Any(d => d.Kind == DocumentKinds.Selfie)));

    public void Submit(DateTimeOffset now)
    {
        RequireMemberCanEdit();
        if (IdentityCheck is not (IdentityCheckStatus.Passed or IdentityCheckStatus.HumanReview))
        {
            throw new VerificationTransitionException("Complete the ID and selfie check first.");
        }

        if (IdentityCheck == IdentityCheckStatus.HumanReview &&
            !(LiveDocuments.Any(d => d.Kind == DocumentKinds.IdPhoto) && LiveDocuments.Any(d => d.Kind == DocumentKinds.Selfie)))
        {
            throw new VerificationTransitionException("For a human check, add a photo of your ID and a selfie.");
        }

        if (!LiveDocuments.Any(d => d.Kind == RequiredDocumentKind(Claim)))
        {
            throw new VerificationTransitionException("Add your document first.");
        }

        Status = VerificationStatus.Submitted;
        SubmittedAt = now;
        ReviewerId = null;
        ReasonCode = null;
        MessageToMember = null;
        UpdatedAt = now;
    }

    public void StartReview(Guid reviewerId, DateTimeOffset now)
    {
        if (Status is not (VerificationStatus.Submitted or VerificationStatus.Appealed))
        {
            throw new VerificationTransitionException($"Cannot start review from {Status}.");
        }

        Status = VerificationStatus.InReview;
        ReviewerId = reviewerId;
        UpdatedAt = now;
    }

    public void Approve(Guid reviewerId, DateTimeOffset now)
    {
        RequireInReviewBy(reviewerId);
        Status = VerificationStatus.Approved;
        IdentityCheck = IdentityCheckStatus.Passed; // a person confirmed identity when it was a human check
        ReasonCode = null;
        MessageToMember = null;
        DecidedAt = now;
        UpdatedAt = now;
        MarkAllDocumentsForDeletion(now);
    }

    public void Reject(Guid reviewerId, string reasonCode, string? message, DateTimeOffset now)
    {
        RequireInReviewBy(reviewerId);
        if (!RejectionReasons.All.Contains(reasonCode))
        {
            throw new ArgumentException("Unknown rejection reason.", nameof(reasonCode));
        }

        Status = VerificationStatus.Rejected;
        ReasonCode = reasonCode;
        MessageToMember = CleanNote(message);
        DecidedAt = now;
        UpdatedAt = now;
        // Delete at decision, keep only the outcome (owner/counsel proposal 2026-12-05). An appeal re-uploads.
        MarkAllDocumentsForDeletion(now);
    }

    public void RequestInfo(Guid reviewerId, string message, DateTimeOffset now)
    {
        RequireInReviewBy(reviewerId);
        MessageToMember = CleanNote(message) ?? throw new ArgumentException("Say what is needed.", nameof(message));
        Status = VerificationStatus.InfoRequested;
        ReasonCode = null;
        UpdatedAt = now;
    }

    public void Appeal(string? note, DateTimeOffset now)
    {
        if (Status != VerificationStatus.Rejected)
        {
            throw new VerificationTransitionException("Only a rejected verification can be appealed.");
        }

        if (!HasDocumentsForReview)
        {
            throw new VerificationTransitionException("Add your document again: we deleted the earlier copy when we decided.");
        }

        AppealNote = CleanNote(note);
        Status = VerificationStatus.Appealed;
        UpdatedAt = now;
    }

    /// <summary>FR-14: revoke on report, expiry or identity change. The profile is hidden until re-review.</summary>
    public void Revoke(string reasonCode, DateTimeOffset now)
    {
        if (Status != VerificationStatus.Approved)
        {
            throw new VerificationTransitionException("Only an approved verification can be revoked.");
        }

        if (!RevocationReasons.All.Contains(reasonCode))
        {
            throw new ArgumentException("Unknown revocation reason.", nameof(reasonCode));
        }

        Status = VerificationStatus.Revoked;
        ReasonCode = reasonCode;
        IdentityCheck = IdentityCheckStatus.NotStarted;
        IdentityAttempts = 0;
        DecidedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Marks every remaining file for deletion; the document job deletes each one and checks storage.</summary>
    public void MarkAllDocumentsForDeletion(DateTimeOffset now)
    {
        foreach (var d in _documents.Where(d => d.DeletedAt is null))
        {
            d.MarkForDeletion(now);
        }
    }

    private void RequireMemberCanEdit()
    {
        if (!MemberCanEdit)
        {
            throw new VerificationTransitionException($"Verification cannot be changed while {Status}.");
        }
    }

    private void RequireInReviewBy(Guid reviewerId)
    {
        if (Status != VerificationStatus.InReview)
        {
            throw new VerificationTransitionException($"Case is {Status}, not in review.");
        }

        if (ReviewerId != reviewerId)
        {
            throw new VerificationTransitionException("Another reviewer is handling this case.");
        }
    }

    private static string? CleanNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note))
        {
            return null;
        }

        var clean = note.Trim();
        return clean.Length <= MaxNoteLength ? clean : clean[..MaxNoteLength];
    }
}
