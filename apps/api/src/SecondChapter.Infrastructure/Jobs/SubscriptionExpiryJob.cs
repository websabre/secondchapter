using Microsoft.EntityFrameworkCore;
using SecondChapter.Domain.Billing;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Infrastructure.Jobs;

/// <summary>Hourly: paid periods that have ended (and are not renewing) become expired.</summary>
public sealed class SubscriptionExpiryJob(AppDbContext db, TimeProvider clock)
{
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var due = await db.Subscriptions.Where(s => (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Cancelled) && s.EndsAt <= now).ToListAsync(ct);
        due.ForEach(s => s.ExpireIfDue(now));
        await db.SaveChangesAsync(ct);
        return due.Count(s => s.Status == SubscriptionStatus.Expired);
    }
}
