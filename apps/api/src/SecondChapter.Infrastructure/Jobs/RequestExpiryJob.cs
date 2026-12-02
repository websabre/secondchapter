using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SecondChapter.Domain.Matching;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Infrastructure.Jobs;

/// <summary>Daily: open likes and number requests past their expiry become "expired" (FR-51), so nobody waits forever.</summary>
public sealed class RequestExpiryJob(AppDbContext db, TimeProvider clock, ILogger<RequestExpiryJob> logger)
{
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var due = await db.Requests
            .Where(r => (r.Status == RequestStatus.Sent || r.Status == RequestStatus.Seen) && r.ExpiresAt <= now)
            .Take(5000).ToListAsync(ct);
        due.ForEach(r => r.ExpireIfDue(now));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Expired {Count} requests", due.Count);
        return due.Count;
    }
}
