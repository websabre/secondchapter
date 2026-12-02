using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Infrastructure.Auditing;

internal sealed class EfAuditWriter(AppDbContext db) : IAuditWriter
{
    public async Task AppendAsync(AuditLogEntry entry, string? staffIp = null, CancellationToken cancellationToken = default)
    {
        await using var tx = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        db.AuditLog.Add(entry);
        await db.SaveChangesAsync(cancellationToken);

        if (AuditLogIp.For(entry, staffIp) is { } ip)
        {
            db.AuditLogIps.Add(ip);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (tx is not null)
        {
            await tx.CommitAsync(cancellationToken);
        }
    }
}
