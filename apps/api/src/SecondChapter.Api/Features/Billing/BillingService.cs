using SecondChapter.Domain.Ops;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Billing;
using SecondChapter.Infrastructure.Billing;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Billing;

/// <summary>
/// Turns a confirmed payment into paid days, exactly once. Used by the app's checkout callback and by the
/// gateway webhook; whichever arrives first wins, and any repeat (including a replayed webhook) changes nothing.
/// </summary>
public sealed class BillingService(AppDbContext db, IOptions<BillingOptions> options, IAuditWriter audit, TimeProvider clock, IFunnel funnel, IOpsCounters counters)
{
    /// <param name="storeEndsAt">App Store: Apple's end date for this period (null for Razorpay and for a week pass).</param>
    public async Task<bool> ActivateAsync(Payment payment, string gatewayPaymentId, CancellationToken ct, DateTimeOffset? storeEndsAt = null)
    {
        var now = clock.GetUtcNow();
        if (!payment.MarkPaid(gatewayPaymentId, now))
        {
            return false; // already paid: no second period, no second charge
        }

        if (payment.MemberId is not { } memberId)
        {
            // The account was deleted before the gateway confirmed: record the money, start no plan. Staff refund it.
            await db.SaveChangesAsync(ct);
            await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.System, "system", "billing.paid_after_deletion", now, $"payment:{payment.Id}",
                $"plan={payment.PlanCode};paise={payment.AmountPaise}"), cancellationToken: ct);
            return true;
        }

        var plan = options.Value.Find(payment.PlanCode)!;
        var current = await db.Subscriptions.Where(s => s.MemberId == memberId && s.EndsAt > now
            && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Cancelled)).OrderByDescending(s => s.EndsAt).FirstOrDefaultAsync(ct);
        if (current is not null && current.PlanCode == plan.Code && plan.Recurring && current.GatewaySubscriptionId == payment.GatewaySubscriptionId)
        {
            current.Renew(plan, payment.Id, now, storeEndsAt);
        }
        else
        {
            db.Subscriptions.Add(Subscription.Start(memberId, plan, payment.Id, payment.GatewaySubscriptionId, now, payment.Store, storeEndsAt));
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{memberId}", "billing.paid", now, $"payment:{payment.Id}",
            $"plan={plan.Code};paise={payment.AmountPaise};store={(payment.Store == PaymentStore.AppStore ? "app_store" : "razorpay")}"), cancellationToken: ct);
        await counters.IncrementAsync(OpsCounterNames.PaymentPaid);
        if (await db.Payments.CountAsync(p => p.MemberId == memberId && p.PaidAt != null, ct) == 1)
        {
            await funnel.RecordAsync(FunnelEvents.FirstPayment, ct);
        }

        return true;
    }

    /// <summary>A renewal charge on a recurring subscription creates its own payment row, keyed by the gateway payment id.</summary>
    public async Task<bool> RenewalAsync(string gatewaySubscriptionId, string gatewayPaymentId, CancellationToken ct)
    {
        if (await db.Payments.AnyAsync(p => p.GatewayPaymentId == gatewayPaymentId, ct))
        {
            return false;
        }

        var first = await db.Payments.Where(p => p.GatewaySubscriptionId == gatewaySubscriptionId).OrderBy(p => p.CreatedAt).FirstOrDefaultAsync(ct);
        if (first is null)
        {
            return false;
        }

        if (first.Status == PaymentStatus.Created)
        {
            return await ActivateAsync(first, gatewayPaymentId, ct); // the first charge arriving by webhook
        }

        var plan = options.Value.Find(first.PlanCode)!;
        var renewal = Payment.Create(first.MemberId, plan, "renewal:" + gatewayPaymentId, clock.GetUtcNow());
        renewal.AttachGateway(null, gatewaySubscriptionId);
        db.Payments.Add(renewal);
        await db.SaveChangesAsync(ct);
        return await ActivateAsync(renewal, gatewayPaymentId, ct);
    }
}
