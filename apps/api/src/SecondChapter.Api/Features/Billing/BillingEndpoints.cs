using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SecondChapter.Api.Admin;
using SecondChapter.Api.Common;
using SecondChapter.Api.Features.Auth;
using SecondChapter.Api.Features.Matching;
using SecondChapter.Api.Internal;
using SecondChapter.Application.Abstractions;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Billing;
using SecondChapter.Domain.Matching;
using SecondChapter.Infrastructure.Billing;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Billing;

/// <summary>FR-80/FR-81: plans, checkout (Razorpay), webhooks, one-tap cancel, refunds and the reply-guarantee report.</summary>
public static class BillingEndpoints
{
    public static IEndpointRouteBuilder MapBillingEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/v1/billing").WithTags("Billing");
        var member = g.MapGroup("").RequireMember();
        member.MapGet("/plans", PlansAsync).WithName("ListPlans")
            .WithSummary("Price, what each plan unlocks, and how many live profiles match your filters now: before you pay.").Produces<PlanScreen>();
        member.MapPost("/checkout", CheckoutAsync).WithName("Checkout").RequireRateLimiting(MemberRateLimits.Checkout)
            .WithSummary("Creates a Razorpay order (week) or subscription (month). Requires an Idempotency-Key header.").Produces<CheckoutView>();
        member.MapPost("/confirm", ConfirmAsync).WithName("ConfirmPayment")
            .WithSummary("Checkout callback; the signature is checked on the server.").Produces<PlanScreen>();
        member.MapPost("/cancel", CancelAsync).WithName("CancelPlan").WithSummary("One tap: stops renewal; paid days stay.").Produces<PlanScreen>();
        g.MapPost("/webhook", WebhookAsync).WithName("RazorpayWebhook").ExcludeFromDescription().DisableAntiforgery();

        var admin = app.MapGroup("/admin/v1/billing").AddEndpointFilter<InternalOnlyFilter>().ExcludeFromDescription();
        admin.MapGet("/payments", PaymentsAsync).RequireStaff(StaffRoles.Support, StaffRoles.Admin);
        admin.MapPost("/payments/{id:guid}/refund", RefundAsync).RequireStaff(StaffRoles.Admin);
        admin.MapPost("/subscriptions/{id:guid}/extend", ExtendAsync).RequireStaff(StaffRoles.Support, StaffRoles.Admin);
        admin.MapGet("/reply-guarantee", ReplyGuaranteeAsync).RequireStaff(StaffRoles.Support, StaffRoles.Admin);
        return app;
    }

    public sealed record PlanView(string Code, int Days, bool Recurring, long PricePaise, string Currency, IReadOnlyList<string> Unlocks);
    public sealed record CurrentPlan(Guid Id, string PlanCode, string Status, bool AutoRenew, DateTimeOffset StartedAt, DateTimeOffset EndsAt);
    public sealed record PlanScreen(bool Available, IReadOnlyList<PlanView> Plans, int LiveMatchingProfiles, IReadOnlyList<string> AlwaysFree, CurrentPlan? Current);
    public sealed record CheckoutRequest(string? Plan);
    public sealed record CheckoutView(Guid PaymentId, string KeyId, string? OrderId, string? SubscriptionId, long AmountPaise, string Currency, string PlanCode);
    public sealed record ConfirmRequest(Guid PaymentId, string? GatewayPaymentId, string? Signature);
    public sealed record AdminPayment(Guid Id, Guid MemberId, string PlanCode, long AmountPaise, long RefundedPaise, string Status, string? GatewayPaymentId,
        DateTimeOffset CreatedAt, DateTimeOffset? PaidAt, Guid? SubscriptionId);
    public sealed record RefundRequest(long? AmountPaise, string? Reason);
    public sealed record ExtendRequest(int Days, string? Reason);
    public sealed record GuaranteeRow(Guid MemberId, string MemberName, Guid SubscriptionId, string PlanCode, DateTimeOffset StartedAt, int ContactsMade,
        int Replies, Guid? LastPaymentId);

    /// <summary>The honest list: only unlocks whose feature flag is on.</summary>
    private static IReadOnlyList<string> Unlocks(FeatureFlags f) =>
        [.. f.ExtraSuggestions ? new[] { $"daily_suggestions_{f.PlusDailySuggestions}" } : [], .. f.ReplyGuarantee ? new[] { "reply_guarantee" } : []];

    private static async Task<PlanScreen> ScreenAsync(Guid memberId, AppDbContext db, DiscoveryService discovery, IOptions<BillingOptions> billing,
        IOptions<FeatureFlags> flags, TimeProvider clock, CancellationToken ct)
    {
        var f = flags.Value;
        var me = await db.Members.SingleAsync(m => m.Id == memberId, ct);
        var now = clock.GetUtcNow();
        var current = await db.Subscriptions.AsNoTracking().Where(s => s.MemberId == memberId && s.EndsAt > now
            && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Cancelled)).OrderByDescending(s => s.EndsAt).FirstOrDefaultAsync(ct);
        var unlocks = Unlocks(f);
        return new PlanScreen(
            f.PaidPlans && unlocks.Count > 0,
            billing.Value.Plans().Select(p => new PlanView(p.Code, p.Days, p.Recurring, p.PricePaise, "INR", unlocks)).ToList(),
            await discovery.IsClearToMatchAsync(memberId, ct) ? await discovery.LiveMatchingCountAsync(me, ct) : 0,
            ["chat_with_matches", "likes", "requests_tracker", "reveal_ladder", $"daily_suggestions_{f.FreeDailySuggestions}"],
            current is null ? null : new CurrentPlan(current.Id, current.PlanCode, SecondChapter.Api.Features.Profile.ProfileProjection.Snake(current.Status), current.AutoRenew, current.StartedAt, current.EndsAt));
    }

    private static async Task<IResult> PlansAsync(HttpContext http, AppDbContext db, DiscoveryService discovery, IOptions<BillingOptions> billing,
        IOptions<FeatureFlags> flags, TimeProvider clock, CancellationToken ct) =>
        TypedResults.Ok(await ScreenAsync(CurrentMember.From(http).Id, db, discovery, billing, flags, clock, ct));

    private static async Task<IResult> CheckoutAsync(CheckoutRequest r, HttpContext http, AppDbContext db, IPaymentGateway gateway,
        IOptions<BillingOptions> billing, IOptions<FeatureFlags> flags, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        if (!flags.Value.PaidPlans || Unlocks(flags.Value).Count == 0)
        {
            return ApiErrors.Problem(StatusCodes.Status503ServiceUnavailable, "plans_unavailable", "Plans are not available right now.");
        }

        var plan = billing.Value.Find(r.Plan);
        if (plan is null)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, "Choose a plan.");
        }

        var key = http.Request.Headers["Idempotency-Key"].ToString();
        if (string.IsNullOrWhiteSpace(key) || key.Length > 64)
        {
            return ApiErrors.BadRequest("idempotency_key_required", "Please update the app.");
        }

        // Same key from the same member: the same checkout, never a second order.
        var existing = await db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.MemberId == me.Id && p.IdempotencyKey == key, ct);
        if (existing is not null)
        {
            return TypedResults.Ok(new CheckoutView(existing.Id, gateway.KeyId, existing.GatewayOrderId, existing.GatewaySubscriptionId, existing.AmountPaise, "INR", existing.PlanCode));
        }

        var payment = Payment.Create(me.Id, plan, key, clock.GetUtcNow());
        var checkout = plan.Recurring
            ? await gateway.CreateSubscriptionAsync(payment.Id, plan.Code, ct)
            : await gateway.CreateOrderAsync(payment.Id, plan.PricePaise, ct);
        payment.AttachGateway(checkout.OrderId, checkout.SubscriptionId);
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new CheckoutView(payment.Id, gateway.KeyId, checkout.OrderId, checkout.SubscriptionId, plan.PricePaise, "INR", plan.Code));
    }

    private static async Task<IResult> ConfirmAsync(ConfirmRequest r, HttpContext http, AppDbContext db, IPaymentGateway gateway, BillingService billingService,
        DiscoveryService discovery, IOptions<BillingOptions> billing, IOptions<FeatureFlags> flags, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var payment = await db.Payments.SingleOrDefaultAsync(p => p.Id == r.PaymentId && p.MemberId == me.Id, ct);
        if (payment is null || string.IsNullOrEmpty(r.GatewayPaymentId) || string.IsNullOrEmpty(r.Signature))
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        if (!gateway.VerifyCheckoutSignature(payment.GatewayOrderId, payment.GatewaySubscriptionId, r.GatewayPaymentId, r.Signature))
        {
            return ApiErrors.Problem(StatusCodes.Status400BadRequest, "payment_unverified", "We could not confirm this payment. You have not been charged twice.");
        }

        await billingService.ActivateAsync(payment, r.GatewayPaymentId, ct);
        return TypedResults.Ok(await ScreenAsync(me.Id, db, discovery, billing, flags, clock, ct));
    }

    private static async Task<IResult> CancelAsync(HttpContext http, AppDbContext db, IPaymentGateway gateway, DiscoveryService discovery,
        IOptions<BillingOptions> billing, IOptions<FeatureFlags> flags, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var now = clock.GetUtcNow();
        foreach (var s in await db.Subscriptions.Where(s => s.MemberId == me.Id && s.Status == SubscriptionStatus.Active).ToListAsync(ct))
        {
            if (s.GatewaySubscriptionId is { } gid)
            {
                await gateway.CancelSubscriptionAsync(gid, ct);
            }

            s.Cancel(now);
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{me.Id}", "billing.cancelled", now, $"member:{me.Id}"), cancellationToken: ct);
        return TypedResults.Ok(await ScreenAsync(me.Id, db, discovery, billing, flags, clock, ct));
    }

    private static async Task<IResult> WebhookAsync(HttpContext http, AppDbContext db, IPaymentGateway gateway, BillingService billingService,
        TimeProvider clock, ILoggerFactory loggers, IOpsCounters counters, CancellationToken ct)
    {
        using var reader = new StreamReader(http.Request.Body, Encoding.UTF8);
        var raw = await reader.ReadToEndAsync(ct);
        var hook = gateway.ParseWebhook(raw, http.Request.Headers["X-Razorpay-Signature"], http.Request.Headers["X-Razorpay-Event-Id"]);
        if (hook is null)
        {
            await counters.IncrementAsync(OpsCounterNames.WebhookRejected);
            return Results.StatusCode(StatusCodes.Status400BadRequest); // bad signature: ignore, never act
        }

        // A replayed event (same id) is acknowledged and ignored: it can never charge or extend twice.
        if (await db.ProcessedWebhooks.AnyAsync(w => w.EventId == hook.EventId, ct))
        {
            return Results.Ok();
        }

        db.ProcessedWebhooks.Add(ProcessedWebhook.Create(hook.EventId, hook.Type, clock.GetUtcNow()));
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Results.Ok(); // a concurrent delivery of the same event won
        }

        switch (hook.Type)
        {
            case "payment.captured" or "order.paid" when hook.OrderId is not null && hook.PaymentId is not null:
                var p = await db.Payments.SingleOrDefaultAsync(x => x.GatewayOrderId == hook.OrderId, ct);
                if (p is not null)
                {
                    await billingService.ActivateAsync(p, hook.PaymentId, ct);
                }

                break;
            case "subscription.charged" when hook.SubscriptionId is not null && hook.PaymentId is not null:
                await billingService.RenewalAsync(hook.SubscriptionId, hook.PaymentId, ct);
                break;
            case "payment.failed" when hook.OrderId is not null:
                var failed = await db.Payments.SingleOrDefaultAsync(x => x.GatewayOrderId == hook.OrderId, ct);
                failed?.MarkFailed(hook.FailureReason);
                await db.SaveChangesAsync(ct);
                await counters.IncrementAsync(OpsCounterNames.PaymentFailed);
                loggers.CreateLogger("Billing").LogWarning("Payment failed for order {OrderId}", hook.OrderId);
                break;
            case "subscription.cancelled" or "subscription.halted" when hook.SubscriptionId is not null:
                foreach (var s in await db.Subscriptions.Where(x => x.GatewaySubscriptionId == hook.SubscriptionId).ToListAsync(ct))
                {
                    s.Cancel(clock.GetUtcNow());
                }

                await db.SaveChangesAsync(ct);
                break;
        }

        return Results.Ok();
    }

    private static async Task<IResult> PaymentsAsync(Guid? memberId, int? page, AppDbContext db, CancellationToken ct)
    {
        var paging = PageRequest.From(page, 50);
        var q = db.Payments.AsNoTracking().Where(p => p.Status != PaymentStatus.Created);
        if (memberId is { } mid)
        {
            q = q.Where(p => p.MemberId == mid);
        }

        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(p => p.CreatedAt).Skip(paging.Skip).Take(paging.PageSize).ToListAsync(ct);
        var ids = rows.Select(r => r.Id).ToList();
        var subs = await db.Subscriptions.AsNoTracking().Where(s => s.LastPaymentId != null && ids.Contains(s.LastPaymentId.Value))
            .ToDictionaryAsync(s => s.LastPaymentId!.Value, s => s.Id, ct);
        return TypedResults.Ok(new PagedList<AdminPayment>(rows.Select(p => new AdminPayment(p.Id, p.MemberId, p.PlanCode, p.AmountPaise, p.RefundedPaise,
            SecondChapter.Api.Features.Profile.ProfileProjection.Snake(p.Status), p.GatewayPaymentId, p.CreatedAt, p.PaidAt, subs.TryGetValue(p.Id, out var sid) ? sid : null)).ToList(),
            paging.Page, paging.PageSize, total));
    }

    private static async Task<IResult> RefundAsync(Guid id, RefundRequest r, HttpContext http, AppDbContext db, IPaymentGateway gateway, IAuditWriter audit,
        TimeProvider clock, CancellationToken ct)
    {
        var staff = StaffActor.From(http);
        var payment = await db.Payments.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (payment?.GatewayPaymentId is null)
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        var amount = r.AmountPaise ?? payment.AmountPaise - payment.RefundedPaise;
        try
        {
            payment.RecordRefund(amount); // validates before money moves
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, ex.Message);
        }

        try
        {
            await gateway.RefundAsync(payment.GatewayPaymentId, amount, ct);
        }
        catch (InvalidOperationException)
        {
            return ApiErrors.Problem(StatusCodes.Status502BadGateway, "refund_failed", "The payment gateway refused the refund. Nothing was recorded.");
        }

        var now = clock.GetUtcNow();
        if (payment.Status == PaymentStatus.Refunded)
        {
            foreach (var s in await db.Subscriptions.Where(s => s.LastPaymentId == payment.Id).ToListAsync(ct))
            {
                if (s.GatewaySubscriptionId is { } gid)
                {
                    await gateway.CancelSubscriptionAsync(gid, ct);
                }

                s.EndForRefund(now);
            }
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, "billing.refunded", now, $"payment:{id}",
            $"paise={amount};reason={r.Reason?.Replace(';', ',')}"), staff.Ip, ct);
        return TypedResults.Ok(new { status = SecondChapter.Api.Features.Profile.ProfileProjection.Snake(payment.Status), refundedPaise = payment.RefundedPaise });
    }

    private static async Task<IResult> ExtendAsync(Guid id, ExtendRequest r, HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var staff = StaffActor.From(http);
        var s = await db.Subscriptions.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (s is null)
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        try
        {
            s.Extend(r.Days);
        }
        catch (ArgumentException ex)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, ex.Message);
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, "billing.extended", clock.GetUtcNow(), $"subscription:{id}",
            $"days={r.Days};reason={r.Reason?.Replace(';', ',')}"), staff.Ip, ct);
        return TypedResults.Ok(new { endsAt = s.EndsAt });
    }

    /// <summary>
    /// FR-81 (applied by hand): paying members who contacted verified, active members and got no reply within 14
    /// days. A reply is an accepted/declined like or number request, or a message back in the same match.
    /// </summary>
    private static async Task<IResult> ReplyGuaranteeAsync(AppDbContext db, DiscoveryService discovery, IOptions<FeatureFlags> flags, TimeProvider clock, CancellationToken ct)
    {
        if (!flags.Value.ReplyGuarantee)
        {
            return TypedResults.Ok(Array.Empty<GuaranteeRow>());
        }

        var now = clock.GetUtcNow();
        var cutoff = now.AddDays(-14);
        var subs = await db.Subscriptions.AsNoTracking()
            .Where(s => s.Status != SubscriptionStatus.Refunded && s.StartedAt <= cutoff && s.EndsAt > now.AddDays(-30)).ToListAsync(ct);
        var visible = discovery.Visible().Select(m => m.Id);
        var rows = new List<GuaranteeRow>();
        foreach (var s in subs)
        {
            var requests = await db.Requests.AsNoTracking()
                .Where(r => r.FromMemberId == s.MemberId && r.Kind != RequestKind.Message && r.SentAt >= s.StartedAt && r.SentAt <= cutoff && visible.Contains(r.ToMemberId))
                .ToListAsync(ct);
            var myMessages = await db.Messages.AsNoTracking().Where(m => m.SenderId == s.MemberId && m.SentAt >= s.StartedAt && m.SentAt <= cutoff)
                .Select(m => new { m.MatchId, m.SentAt }).ToListAsync(ct);
            var contacts = requests.Count + myMessages.Select(m => m.MatchId).Distinct().Count();
            if (contacts == 0)
            {
                continue;
            }

            var replies = requests.Count(r => r.RespondedAt is { } at && at - r.SentAt <= TimeSpan.FromDays(14)
                && r.Status is RequestStatus.Accepted or RequestStatus.Declined);
            foreach (var conversation in myMessages.GroupBy(m => m.MatchId))
            {
                var first = conversation.Min(m => m.SentAt);
                if (await db.Messages.AnyAsync(m => m.MatchId == conversation.Key && m.SenderId != s.MemberId && m.SentAt >= first && m.SentAt <= first.AddDays(14), ct))
                {
                    replies++;
                }
            }

            if (replies == 0)
            {
                var name = await db.MemberProfiles.Where(p => p.MemberId == s.MemberId).Select(p => p.Name).SingleOrDefaultAsync(ct);
                rows.Add(new GuaranteeRow(s.MemberId, name ?? "(no name)", s.Id, s.PlanCode, s.StartedAt, contacts, 0, s.LastPaymentId));
            }
        }

        return TypedResults.Ok(rows);
    }
}
