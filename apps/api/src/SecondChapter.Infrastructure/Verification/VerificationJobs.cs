using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Verification;
using SecondChapter.Infrastructure.Documents;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Infrastructure.Verification;

/// <summary>
/// FR-13: verification documents are deleted after review and the deletion is checked against storage.
/// Only the outcome, the document metadata (kind, size, dates) and the audit record remain.
/// </summary>
public sealed class VerificationDocumentJob(
    AppDbContext db, IDocumentStore store, IAuditWriter audit, TimeProvider clock,
    IOptions<DocumentsOptions> options, ILogger<VerificationDocumentJob> logger)
{
    public const string StoragePrefix = "verification/";

    /// <summary>Deletes one document's object, then proves it is gone. Throws (and Hangfire retries) if it is not.</summary>
    public async Task DeleteAsync(Guid documentId, CancellationToken ct = default)
    {
        var doc = await db.VerificationDocuments.SingleOrDefaultAsync(d => d.Id == documentId, ct);
        if (doc is null || doc.DeletionVerifiedAt is not null)
        {
            return;
        }

        await store.DeleteAsync(doc.StorageKey, ct);
        if (await store.ExistsAsync(doc.StorageKey, ct))
        {
            logger.LogError("Verification document {DocumentId} still exists after delete", doc.Id);
            throw new InvalidOperationException($"Document {doc.Id} still exists in storage after delete.");
        }

        var now = clock.GetUtcNow();
        doc.MarkDeleted(now, verified: true);
        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.System, "system", "verification.document.deleted", now,
            $"verification:{doc.CaseId}", $"document={doc.Id};kind={doc.Kind};verified=true"), cancellationToken: ct);
    }

    /// <summary>
    /// Hourly: finishes pending deletions, makes sure no decided case keeps a file, and removes objects in the
    /// bucket that no live document points to (orphans older than a day).
    /// </summary>
    public async Task<int> SweepAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        // Backstop: a decided case (approved or rejected) never keeps files. Decisions already mark them; this
        // catches anything left behind, for example by a crash between the decision and the job.
        var decided = await db.VerificationCases
            .Where(c => (c.Status == VerificationStatus.Rejected || c.Status == VerificationStatus.Approved)
                && c.DecidedAt < now.AddHours(-1))
            .ToListAsync(ct);
        foreach (var c in decided.Where(c => c.LiveDocuments.Any()))
        {
            c.MarkAllDocumentsForDeletion(now);
        }

        await db.SaveChangesAsync(ct);

        var pending = await db.VerificationDocuments
            .Where(d => d.DeleteRequestedAt != null && d.DeletionVerifiedAt == null)
            .Select(d => d.Id).Take(500).ToListAsync(ct);
        foreach (var id in pending)
        {
            await DeleteAsync(id, ct);
        }

        var live = (await db.VerificationDocuments.Where(d => d.DeletedAt == null).Select(d => d.StorageKey).ToListAsync(ct)).ToHashSet();
        var orphans = (await store.ListOlderThanAsync(StoragePrefix, now.AddHours(-options.Value.OrphanGraceHours), ct))
            .Where(k => !live.Contains(k)).ToList();
        foreach (var key in orphans)
        {
            await store.DeleteAsync(key, ct);
        }

        if (orphans.Count > 0)
        {
            await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.System, "system", "verification.orphans.deleted", now,
                detail: $"count={orphans.Count}"), cancellationToken: ct);
        }

        return pending.Count + orphans.Count;
    }
}

/// <summary>Account deletion (FR-70): removes this member's verification files from storage first.</summary>
internal sealed class VerificationMemberEraser(AppDbContext db, IDocumentStore store, ILogger<VerificationMemberEraser> logger) : IMemberDataEraser
{
    public async Task EraseAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var keys = await db.VerificationDocuments
            .Where(d => d.DeletedAt == null && db.VerificationCases.Any(c => c.Id == d.CaseId && c.MemberId == memberId))
            .Select(d => d.StorageKey).ToListAsync(cancellationToken);
        foreach (var key in keys)
        {
            await store.DeleteAsync(key, cancellationToken);
            if (await store.ExistsAsync(key, cancellationToken))
            {
                throw new InvalidOperationException("Verification document still exists after delete.");
            }
        }

        logger.LogInformation("Erased {Count} verification documents for a deleted member", keys.Count);
    }
}

/// <summary>FR-02 + FR-14: a verified member who changes name, gender or date of birth goes back to review.</summary>
internal sealed class VerificationIdentityListener(AppDbContext db, IAuditWriter audit, TimeProvider clock) : IIdentityChangeListener
{
    public async Task IdentityChangedAsync(Guid memberId, IReadOnlyList<string> changedFields, CancellationToken cancellationToken)
    {
        var c = await db.VerificationCases.SingleOrDefaultAsync(x => x.MemberId == memberId, cancellationToken);
        if (c is null || c.Status != VerificationStatus.Approved)
        {
            return;
        }

        var now = clock.GetUtcNow();
        c.Revoke(RevocationReasons.IdentityChanged, now);
        await db.SaveChangesAsync(cancellationToken);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.System, "system", "verification.revoked", now,
            $"verification:{c.Id}", $"reason={RevocationReasons.IdentityChanged};fields={string.Join(',', changedFields)}"), cancellationToken: cancellationToken);
    }
}
