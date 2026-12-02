using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Support;
using SecondChapter.Infrastructure.Messaging;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Infrastructure.Jobs;

/// <summary>Every 15 minutes: tickets with no staff reply past their response time go to the named owner (FR-90).</summary>
public sealed class SupportEscalationJob(AppDbContext db, IOptions<SupportOptions> options, IAuditWriter audit, TimeProvider clock,
    ILogger<SupportEscalationJob> logger)
{
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var owner = options.Value.EscalationOwnerStaffId;
        var due = await db.SupportTickets.Where(t => t.Status == TicketStatus.Open && t.EscalatedAt == null && t.ResponseDueAt < now).ToListAsync(ct);
        if (due.Count > 0 && owner is null)
        {
            logger.LogError("{Count} support tickets are overdue but Support:EscalationOwnerStaffId is not set", due.Count);
            return 0;
        }

        foreach (var t in due)
        {
            t.Escalate(owner!.Value, now);
            await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.System, "system", "support.escalated", now, $"ticket:{t.Id}",
                $"owner=staff:{owner}"), cancellationToken: ct);
        }

        await db.SaveChangesAsync(ct);
        if (due.Count > 0)
        {
            logger.LogWarning("Escalated {Count} unanswered support tickets", due.Count);
        }

        return due.Count;
    }
}
