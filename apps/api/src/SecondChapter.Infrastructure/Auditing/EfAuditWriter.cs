using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Infrastructure.Auditing;

internal sealed class EfAuditWriter(AppDbContext db) : IAuditWriter
{
    public async Task AppendAsync(AuditLogEntry entry, CancellationToken cancellationToken = default)
    {
        db.AuditLog.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
    }
}
