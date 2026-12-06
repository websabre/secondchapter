using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Messaging;
using SecondChapter.Infrastructure.Billing;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Infrastructure.Jobs;

/// <summary>
/// Daily at 10:00 IST (owner decision I-Q2, docs/billing/plan-terms.md): from <see cref="ReminderDays"/> days before
/// the free-Plus pilot ends, one in-app notice to each live member that it is ending. It opens the plan screen, which
/// shows the date and the prices after it, and says nothing is charged unless the member chooses a plan.
/// <para>
/// Does nothing until <c>Features:FreePlusUntil</c> is set and <c>Features:FreePlusForAll</c> is on. Live means active
/// (not paused, suspended or being deleted) and seen in the last 14 days, the same window the feeds use. The notice
/// itself is the "once only" marker: a member who already has one created inside this window is skipped, so moving
/// the end date later sends one more reminder for the new date. Notifications are kept 180 days, longer than any window.
/// </para>
/// </summary>
public sealed class PilotEndingJob(AppDbContext db, IOptions<FeatureFlags> features, TimeProvider clock)
{
    public const int ReminderDays = 7;
    private static readonly TimeSpan ActiveWindow = TimeSpan.FromDays(14);

    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        var f = features.Value;
        var now = clock.GetUtcNow();
        if (!f.FreePlusForAll || f.FreePlusUntil is not { } endsAt || endsAt <= now || endsAt - now > TimeSpan.FromDays(ReminderDays))
        {
            return 0;
        }

        var windowStart = endsAt.AddDays(-ReminderDays);
        var activeSince = now - ActiveWindow;
        var total = 0;
        while (true)
        {
            var due = await db.Members
                .Where(m => m.Status == MemberStatus.Active && m.LastActiveAt >= activeSince
                    && !db.Notifications.Any(n => n.MemberId == m.Id && n.Type == Notification.Types.PilotEnding && n.CreatedAt >= windowStart))
                .OrderBy(m => m.Id).Select(m => m.Id).Take(1000).ToListAsync(ct);
            if (due.Count == 0)
            {
                return total;
            }

            // The plan screen has no id of its own; the member's id keeps the target non-empty.
            db.Notifications.AddRange(due.Select(id => Notification.Create(id, Notification.Types.PilotEnding, null, Notification.Targets.Plan, id, now)));
            await db.SaveChangesAsync(ct);
            total += due.Count;
        }
    }
}
