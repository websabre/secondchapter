using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Members;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Infrastructure.Jobs;

/// <summary>
/// Delete means deleted (FR-70). Removes a member and everything tied to them. Enqueued when the member
/// asks; an hourly sweep re-runs anything still pending, so deletion completes well within 24 hours.
/// Only an audit record with the member's random id remains.
/// Each module that stores member data adds its own step here (M3: verification documents; M4: photos).
/// </summary>
public sealed class MemberDeletionJob(
    AppDbContext db, IEnumerable<IMemberDataEraser> erasers, IAuditWriter audit, TimeProvider clock, ILogger<MemberDeletionJob> logger)
{
    public async Task RunAsync(Guid memberId, CancellationToken ct = default)
    {
        var member = await db.Members.SingleOrDefaultAsync(m => m.Id == memberId, ct);
        if (member is null || member.Status != MemberStatus.PendingDeletion)
        {
            return;
        }

        foreach (var eraser in erasers)
        {
            await eraser.EraseAsync(memberId, ct); // external data first (object storage), so nothing is orphaned
        }

        await db.WaitlistEntries.Where(w => w.Phone == member.Phone).ExecuteDeleteAsync(ct);
        // Payments: attempts where no money moved are deleted; paid or refunded ones are accounting records, kept
        // detached from the person (no member id) for the period the CA confirms. The privacy policy says so.
        var now = clock.GetUtcNow();
        await db.Payments.Where(p => p.MemberId == memberId && p.PaidAt == null).ExecuteDeleteAsync(ct);
        await db.Payments.Where(p => p.MemberId == memberId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.MemberId, (Guid?)null).SetProperty(p => p.DetachedAt, now), ct);
        // Other members' notifications about this member (no foreign key: the actor is optional by design).
        await db.Notifications.Where(n => n.ActorId == memberId).ExecuteDeleteAsync(ct);
        db.Members.Remove(member); // cascades: profile, consents, refresh tokens
        await db.SaveChangesAsync(ct);

        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.System, "system", "member.deleted",
            clock.GetUtcNow(), $"member:{memberId}"), cancellationToken: ct);
        logger.LogInformation("Member {MemberId} deleted", memberId);
    }

    /// <summary>Hourly backstop: finishes any deletion still pending after 30 minutes.</summary>
    public async Task<int> SweepAsync(CancellationToken ct = default)
    {
        var cutoff = clock.GetUtcNow().AddMinutes(-30);
        var pending = await db.Members.AsNoTracking()
            .Where(m => m.Status == MemberStatus.PendingDeletion && m.DeletionRequestedAt < cutoff)
            .Select(m => m.Id).Take(500).ToListAsync(ct);
        foreach (var id in pending)
        {
            await RunAsync(id, ct);
        }

        return pending.Count;
    }
}

/// <summary>Removes one module's data for a member being deleted (e.g. files in object storage).</summary>
public interface IMemberDataEraser
{
    Task EraseAsync(Guid memberId, CancellationToken cancellationToken);
}
