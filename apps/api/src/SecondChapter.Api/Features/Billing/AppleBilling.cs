using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SecondChapter.Api.Common;
using SecondChapter.Api.Features.Auth;
using SecondChapter.Api.Features.Matching;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Billing;
using SecondChapter.Domain.Ops;
using SecondChapter.Infrastructure.Billing;
using SecondChapter.Infrastructure.Billing.Apple;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Billing;

/// <summary>
/// Apple in-app purchase for iOS (owner decision 2026-12-06; docs/billing/apple-iap.md). The app buys with StoreKit 2
/// and sends the signed transaction; Apple's server notifications keep the plan in step afterwards. Every transaction
/// is checked against Apple's certificate chain, the bundle ID, the product list and the member it was bought for.
/// </summary>
public static class AppleBillingEndpoints
{
    public sealed record AppleVerifyRequest(string? SignedTransaction, int? TermsVersion);

    public sealed record AppleNotificationRequest(string? SignedPayload);

    public static RouteGroupBuilder MapAppleBilling(this RouteGroupBuilder billing)
    {
        billing.MapGroup("/apple").RequireMember().MapPost("/verify", VerifyAsync).RequireRateLimiting(MemberRateLimits.Checkout).WithName("AppleVerifyPurchase")
            .WithSummary("iOS: records a StoreKit 2 purchase (or a restored one) after checking Apple's signature. Safe to repeat.")
            .Produces<BillingEndpoints.PlanScreen>();
        billing.MapPost("/apple/notifications", NotificationAsync).WithName("AppleServerNotification").ExcludeFromDescription().DisableAntiforgery();
        return billing;
    }

    private static async Task<IResult> VerifyAsync(AppleVerifyRequest r, HttpContext http, AppDbContext db, AppleSignedData signed, AppleBillingService apple,
        DiscoveryService discovery, IOptions<AppleStoreOptions> appleOptions, IOptions<BillingOptions> billing, IOptions<FeatureFlags> flags, TimeProvider clock,
        CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        if (!appleOptions.Value.Enabled)
        {
            return ApiErrors.Problem(StatusCodes.Status503ServiceUnavailable, "plans_unavailable", "Plans are not available right now.");
        }

        var payload = signed.Verify(r.SignedTransaction);
        var transaction = payload is { } p ? AppleTransaction.From(p) : null;
        if (transaction is null)
        {
            return ApiErrors.Problem(StatusCodes.Status400BadRequest, "payment_unverified", "We could not confirm this purchase with Apple. You have not been charged twice.");
        }

        // The purchase was made in the app for this member (appAccountToken = member ID). A purchase made for another
        // account is never moved here: one person, one account.
        if (transaction.AppAccountToken != me.Id)
        {
            return ApiErrors.Problem(StatusCodes.Status409Conflict, "purchase_other_account", "This purchase belongs to another Second Chapter account.");
        }

        var outcome = await apple.ApplyAsync(transaction, r.TermsVersion ?? billing.Value.TermsVersion, ct);
        if (outcome is not AppleOutcome.Applied)
        {
            return ApiErrors.Problem(StatusCodes.Status400BadRequest, "payment_unverified", "We could not confirm this purchase with Apple. You have not been charged twice.");
        }

        return TypedResults.Ok(await BillingEndpoints.ScreenForAsync(me.Id, db, discovery, billing, flags, appleOptions, clock, ct));
    }

    /// <summary>
    /// App Store Server Notifications, version 2. A bad signature gets 400 and changes nothing; anything verified gets 200,
    /// once per notificationUUID (Apple retries until it gets a 200).
    /// </summary>
    private static async Task<IResult> NotificationAsync(AppleNotificationRequest r, AppDbContext db, AppleSignedData signed, AppleBillingService apple,
        IOptions<AppleStoreOptions> appleOptions, IOpsCounters counters, ILoggerFactory loggers, TimeProvider clock, CancellationToken ct)
    {
        var log = loggers.CreateLogger("Billing.Apple");
        if (!appleOptions.Value.Enabled)
        {
            return Results.NotFound();
        }

        if (signed.Verify(r.SignedPayload) is not { } payload)
        {
            await counters.IncrementAsync(OpsCounterNames.WebhookRejected);
            return Results.BadRequest();
        }

        string? Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        var uuid = Str(payload, "notificationUUID");
        var type = Str(payload, "notificationType");
        var subtype = Str(payload, "subtype");
        if (uuid is null || type is null || !payload.TryGetProperty("data", out var data))
        {
            return Results.Ok(); // e.g. a summary notification: nothing to apply
        }

        if (Str(data, "bundleId") != appleOptions.Value.BundleId)
        {
            log.LogWarning("App Store notification {Type} for another bundle ignored", type);
            return Results.Ok();
        }

        var eventId = "apple:" + uuid;
        if (await db.ProcessedWebhooks.AnyAsync(w => w.EventId == eventId, ct))
        {
            return Results.Ok();
        }

        db.ProcessedWebhooks.Add(ProcessedWebhook.Create(eventId, type.Length > 60 ? type[..60] : type, clock.GetUtcNow()));
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Results.Ok(); // a concurrent delivery of the same notification won
        }

        var transaction = signed.Verify(Str(data, "signedTransactionInfo")) is { } t ? AppleTransaction.From(t) : null;
        if (transaction is null)
        {
            log.LogInformation("App Store notification {Type} carried no transaction", type);
            return Results.Ok();
        }

        switch (type)
        {
            case "SUBSCRIBED" or "DID_RENEW" or "OFFER_REDEEMED" or "ONE_TIME_CHARGE" or "REFUND" or "REVOKE":
                var outcome = await apple.ApplyAsync(transaction, termsVersion: null, ct);
                if (outcome is not AppleOutcome.Applied)
                {
                    log.LogWarning("App Store notification {Type} not applied: {Outcome}", type, outcome);
                }

                break;
            case "DID_CHANGE_RENEWAL_STATUS":
                await apple.RenewalStatusAsync(transaction.OriginalTransactionId, subtype == "AUTO_RENEW_ENABLED", ct);
                break;
            case "EXPIRED" or "GRACE_PERIOD_EXPIRED":
                await apple.EndedAsync(transaction.OriginalTransactionId, ct);
                break;
            case "DID_FAIL_TO_RENEW":
                await counters.IncrementAsync(OpsCounterNames.PaymentFailed);
                log.LogWarning("App Store renewal failed ({Subtype})", subtype ?? "none");
                break;
        }

        return Results.Ok();
    }
}

public enum AppleOutcome { Applied, WrongApp, Sandbox, UnknownProduct }

/// <summary>Applies verified App Store transactions to payments and plans, each transaction exactly once.</summary>
public sealed class AppleBillingService(AppDbContext db, BillingService billing, IOptions<AppleStoreOptions> apple, IOptions<BillingOptions> plans,
    IHostEnvironment env, IAuditWriter audit, TimeProvider clock, ILogger<AppleBillingService> logger)
{
    public async Task<AppleOutcome> ApplyAsync(AppleTransaction t, int? termsVersion, CancellationToken ct)
    {
        var o = apple.Value;
        if (t.BundleId != o.BundleId)
        {
            return AppleOutcome.WrongApp;
        }

        // Production: real money. Sandbox: TestFlight and App Review. Xcode: StoreKit testing on a developer's Mac.
        var allowed = t.Environment == "Production" || (t.Environment == "Sandbox" && o.AcceptSandbox) || (t.Environment == "Xcode" && !env.IsProduction());
        if (!allowed)
        {
            return AppleOutcome.Sandbox;
        }

        var plan = plans.Value.Find(o.PlanFor(t.ProductId));
        if (plan is null)
        {
            return AppleOutcome.UnknownProduct;
        }

        var now = clock.GetUtcNow();
        var key = "apple:" + t.TransactionId;
        var payment = await db.Payments.FirstOrDefaultAsync(p => p.GatewayPaymentId == t.TransactionId || p.IdempotencyKey == key, ct);
        if (payment is null)
        {
            var memberId = await MemberForAsync(t, ct);
            payment = Payment.CreateAppStore(memberId, plan, t.TransactionId, t.OriginalTransactionId, t.AmountPaise, t.Environment, now,
                termsVersion ?? plans.Value.TermsVersion);
            db.Payments.Add(payment);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // The app and a notification delivered the same transaction at once: the other one recorded it.
                db.ChangeTracker.Clear();
                payment = await db.Payments.FirstAsync(p => p.GatewayPaymentId == t.TransactionId || p.IdempotencyKey == key, ct);
            }

            if (t.RevocationDate is null)
            {
                // A week pass has no Apple end date: it runs for the plan's days from the purchase.
                var endsAt = t.ExpiresDate ?? (plan.Recurring ? null : t.PurchaseDate.AddDays(plan.Days));
                await billing.ActivateAsync(payment, t.TransactionId, ct, endsAt);
                if (endsAt is { } end && end <= now)
                {
                    // A restored, already finished period: recorded, but it opens nothing.
                    await EndedAsync(t.OriginalTransactionId, ct);
                }
            }
            else
            {
                payment.MarkPaid(t.TransactionId, now); // refunded before we saw it: record the money, open no plan
                await db.SaveChangesAsync(ct);
            }
        }

        if (t.RevocationDate is not null)
        {
            await RevokeAsync(payment, ct);
        }

        return AppleOutcome.Applied;
    }

    /// <summary>The member the purchase was made for (appAccountToken), or the owner of the same Apple subscription. Null if deleted.</summary>
    private async Task<Guid?> MemberForAsync(AppleTransaction t, CancellationToken ct)
    {
        if (t.AppAccountToken is { } token && await db.Members.AnyAsync(m => m.Id == token, ct))
        {
            return token;
        }

        var owner = await db.Subscriptions.Where(s => s.Store == PaymentStore.AppStore && s.GatewaySubscriptionId == t.OriginalTransactionId)
            .OrderByDescending(s => s.EndsAt).Select(s => (Guid?)s.MemberId).FirstOrDefaultAsync(ct);
        if (owner is null)
        {
            logger.LogWarning("App Store transaction for no current member: recorded detached");
        }

        return owner;
    }

    /// <summary>Apple refunded or revoked a purchase: the money is recorded as refunded and its period ends now.</summary>
    private async Task RevokeAsync(Payment payment, CancellationToken ct)
    {
        if (payment.Status == PaymentStatus.Refunded)
        {
            return;
        }

        var now = clock.GetUtcNow();
        payment.RecordStoreRefund();
        foreach (var s in await db.Subscriptions.Where(s => s.LastPaymentId == payment.Id).ToListAsync(ct))
        {
            s.EndForRefund(now);
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.System, "app_store", "billing.refunded", now, $"payment:{payment.Id}",
            $"paise={payment.AmountPaise};reason=apple"), cancellationToken: ct);
    }

    /// <summary>The member turned automatic renewal off (or back on) in Apple's settings. Paid days always stay.</summary>
    public async Task RenewalStatusAsync(string originalTransactionId, bool autoRenew, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        foreach (var s in await AppleSubscriptions(originalTransactionId).ToListAsync(ct))
        {
            if (autoRenew)
            {
                s.ResumeRenewal(now);
            }
            else
            {
                s.Cancel(now);
            }
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task EndedAsync(string originalTransactionId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        foreach (var s in await AppleSubscriptions(originalTransactionId).ToListAsync(ct))
        {
            s.StoreEnded(now);
        }

        await db.SaveChangesAsync(ct);
    }

    private IQueryable<Subscription> AppleSubscriptions(string originalTransactionId) =>
        db.Subscriptions.Where(s => s.Store == PaymentStore.AppStore && s.GatewaySubscriptionId == originalTransactionId
            && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Cancelled));
}
