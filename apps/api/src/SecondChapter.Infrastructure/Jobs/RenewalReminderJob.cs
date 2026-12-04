using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SecondChapter.Domain.Billing;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Messaging;
using SecondChapter.Infrastructure.Billing;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Infrastructure.Jobs;

/// <summary>
/// Hourly: an in-app notice a few days (Billing:RenewalReminderDays, 3) before an automatic renewal, once per renewal.
/// It opens the plan screen, which shows the date, the amount and the one-tap "Stop renewal". This is a real event
/// with no actor, so the "only live members notify" rule does not apply. Razorpay's own pre-debit notice is separate.
/// </summary>
public sealed class RenewalReminderJob(AppDbContext db, IOptions<BillingOptions> options, TimeProvider clock)
{
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var window = TimeSpan.FromDays(Math.Max(1, options.Value.RenewalReminderDays));
        var horizon = now + window;
        var due = await db.Subscriptions
            .Where(s => s.Status == SubscriptionStatus.Active && s.AutoRenew && s.EndsAt > now && s.EndsAt <= horizon
                && (s.RenewalRemindedFor == null || s.RenewalRemindedFor != s.EndsAt)
                && db.Members.Any(m => m.Id == s.MemberId && (m.Status == MemberStatus.Active || m.Status == MemberStatus.Paused)))
            .Take(1000).ToListAsync(ct);
        foreach (var s in due.Where(s => s.NeedsRenewalReminder(now, window)))
        {
            db.Notifications.Add(Notification.Create(s.MemberId, Notification.Types.PlanRenewing, null, Notification.Targets.Plan, s.Id, now));
            s.MarkRenewalReminded();
        }

        await db.SaveChangesAsync(ct);
        return due.Count;
    }
}
