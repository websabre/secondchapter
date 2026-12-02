namespace SecondChapter.Domain.Verification;

public static class DocumentKinds
{
    public const string Decree = "decree";
    public const string DeathCertificate = "death_certificate";
    public const string IdPhoto = "id_photo";
    public const string Selfie = "selfie";

    public static readonly IReadOnlyList<string> All = [Decree, DeathCertificate, IdPhoto, Selfie];
}

/// <summary>
/// A file a member uploaded for verification. The file lives encrypted in private object storage under a
/// random key; this row holds only metadata. After review the file is deleted, and the deletion is checked
/// against storage (<see cref="DeletionVerifiedAt"/>). Never log or send the content anywhere.
/// </summary>
public sealed class VerificationDocument
{
    public const long MaxBytes = 10 * 1024 * 1024;

    public static readonly IReadOnlyList<string> AllowedContentTypes = ["image/jpeg", "image/png", "application/pdf"];

    public Guid Id { get; private set; }
    public Guid CaseId { get; private set; }
    public string Kind { get; private set; } = default!;
    public string StorageKey { get; private set; } = default!;
    public string ContentType { get; private set; } = default!;
    public long SizeBytes { get; private set; }
    public DateTimeOffset UploadedAt { get; private set; }

    /// <summary>Set when the document should be removed from storage (after review, or replaced).</summary>
    public DateTimeOffset? DeleteRequestedAt { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    /// <summary>Set only after storage confirmed the object no longer exists.</summary>
    public DateTimeOffset? DeletionVerifiedAt { get; private set; }

    public bool PendingDeletion => DeleteRequestedAt is not null && DeletedAt is null;

    private VerificationDocument() { }

    public static VerificationDocument Create(Guid caseId, string kind, string contentType, long sizeBytes, DateTimeOffset now)
    {
        if (!DocumentKinds.All.Contains(kind))
        {
            throw new ArgumentException("Unknown document kind.", nameof(kind));
        }

        if (!AllowedContentTypes.Contains(contentType))
        {
            throw new ArgumentException("Only JPEG, PNG or PDF.", nameof(contentType));
        }

        if (sizeBytes is <= 0 or > MaxBytes)
        {
            throw new ArgumentException("File must be up to 10 MB.", nameof(sizeBytes));
        }

        var id = Guid.CreateVersion7(now);
        return new VerificationDocument
        {
            Id = id,
            CaseId = caseId,
            Kind = kind,
            // Random, meaningless key: nothing about the member or the document in the object name.
            StorageKey = $"verification/{Guid.NewGuid():N}",
            ContentType = contentType,
            SizeBytes = sizeBytes,
            UploadedAt = now,
        };
    }

    public void MarkForDeletion(DateTimeOffset now) => DeleteRequestedAt ??= now;

    public void MarkDeleted(DateTimeOffset now, bool verified)
    {
        DeleteRequestedAt ??= now;
        DeletedAt ??= now;
        if (verified)
        {
            DeletionVerifiedAt ??= now;
        }
    }
}
