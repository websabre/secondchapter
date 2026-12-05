namespace SecondChapter.Domain.Billing;

/// <summary>A paid plan (FR-80). Prices come from configuration, in paise, GST included (owner decision 2026-12-04).</summary>
public sealed record Plan(string Code, int Days, bool Recurring, long PricePaise);

public enum PaymentStatus { Created = 1, Paid = 2, Failed = 3, Refunded = 4, PartiallyRefunded = 5 }

/// <summary>
/// One checkout attempt with the gateway. Unique per member idempotency key and per gateway payment id.
/// Paid and refunded payments are accounting records: when the member deletes their account they are kept, detached
/// (MemberId becomes null, DetachedAt is set), for the period the CA confirms (Retention:AccountingRecordsYears).
/// </summary>
public sealed class Payment
{
    public Guid Id { get; private set; }

    /// <summary>Null once the member has deleted their account (the record is then detached).</summary>
    public Guid? MemberId { get; private set; }

    public DateTimeOffset? DetachedAt { get; private set; }

    /// <summary>True for records that must be kept for accounting: money moved (paid, refunded or partly refunded).</summary>
    public bool IsAccountingRecord => PaidAt is not null;
    public string PlanCode { get; private set; } = default!;
    public long AmountPaise { get; private set; }
    public string IdempotencyKey { get; private set; } = default!;
    public string? GatewayOrderId { get; private set; }
    public string? GatewaySubscriptionId { get; private set; }
    public string? GatewayPaymentId { get; private set; }
    public PaymentStatus Status { get; private set; }
    public string? FailureReason { get; private set; }
    public long RefundedPaise { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }

    /// <summary>The plan terms version (price, renewal, cancellation, refunds) the member saw when paying.</summary>
    public int TermsVersion { get; private set; }

    private Payment() { }

    /// <remarks><paramref name="memberId"/> is null only for a renewal charged after the account was deleted (staff refund it).</remarks>
    public static Payment Create(Guid? memberId, Plan plan, string idempotencyKey, DateTimeOffset now, int termsVersion = 1) => new()
    {
        TermsVersion = termsVersion,
        Id = Guid.CreateVersion7(now),
        MemberId = memberId,
        PlanCode = plan.Code,
        AmountPaise = plan.PricePaise,
        IdempotencyKey = idempotencyKey,
        Status = PaymentStatus.Created,
        CreatedAt = now,
    };

    public void AttachGateway(string? orderId, string? subscriptionId)
    {
        GatewayOrderId = orderId;
        GatewaySubscriptionId = subscriptionId;
    }

    /// <summary>Returns false when already paid (a replayed webhook or a double confirmation changes nothing).</summary>
    public bool MarkPaid(string gatewayPaymentId, DateTimeOffset now)
    {
        if (Status is PaymentStatus.Paid or PaymentStatus.Refunded or PaymentStatus.PartiallyRefunded)
        {
            return false;
        }

        GatewayPaymentId = gatewayPaymentId;
        Status = PaymentStatus.Paid;
        PaidAt = now;
        FailureReason = null;
        return true;
    }

    public void MarkFailed(string? reason)
    {
        if (Status == PaymentStatus.Created)
        {
            Status = PaymentStatus.Failed;
            FailureReason = reason is { Length: > 100 } ? reason[..100] : reason;
        }
    }

    public void RecordRefund(long paise)
    {
        if (Status is not (PaymentStatus.Paid or PaymentStatus.PartiallyRefunded))
        {
            throw new InvalidOperationException("Only a paid payment can be refunded.");
        }

        if (paise <= 0 || RefundedPaise + paise > AmountPaise)
        {
            throw new ArgumentException("Refund must be between 1 paise and the amount left.", nameof(paise));
        }

        RefundedPaise += paise;
        Status = RefundedPaise == AmountPaise ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;
    }
}

public enum SubscriptionStatus { Active = 1, Cancelled = 2, Expired = 3, Refunded = 4 }

/// <summary>
/// A paid period. One-tap cancel stops renewal; access continues until EndsAt (honest: no access lost that was
/// paid for). The reply guarantee (FR-81) uses StartedAt and message data; it is applied by hand (extend/refund).
/// </summary>
public sealed class Subscription
{
    public Guid Id { get; private set; }
    public Guid MemberId { get; private set; }
    public string PlanCode { get; private set; } = default!;
    public SubscriptionStatus Status { get; private set; }
    public bool AutoRenew { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public Guid? LastPaymentId { get; private set; }
    public string? GatewaySubscriptionId { get; private set; }
    public int ExtendedDays { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }

    /// <summary>The period end a renewal reminder was sent for, so each renewal is announced once.</summary>
    public DateTimeOffset? RenewalRemindedFor { get; private set; }

    private Subscription() { }

    /// <summary>True when this auto-renewing period ends within <paramref name="window"/> and no reminder went out for it yet.</summary>
    public bool NeedsRenewalReminder(DateTimeOffset now, TimeSpan window) =>
        Status == SubscriptionStatus.Active && AutoRenew && EndsAt > now && EndsAt <= now + window && RenewalRemindedFor != EndsAt;

    public void MarkRenewalReminded() => RenewalRemindedFor = EndsAt;

    public static Subscription Start(Guid memberId, Plan plan, Guid paymentId, string? gatewaySubscriptionId, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        MemberId = memberId,
        PlanCode = plan.Code,
        Status = SubscriptionStatus.Active,
        AutoRenew = plan.Recurring,
        StartedAt = now,
        EndsAt = now.AddDays(plan.Days),
        LastPaymentId = paymentId,
        GatewaySubscriptionId = gatewaySubscriptionId,
    };

    public bool IsActive(DateTimeOffset now) => Status is SubscriptionStatus.Active or SubscriptionStatus.Cancelled && now < EndsAt;

    /// <summary>A renewal charge (recurring plan): extends from the later of now and the current end.</summary>
    public void Renew(Plan plan, Guid paymentId, DateTimeOffset now)
    {
        EndsAt = (EndsAt > now ? EndsAt : now).AddDays(plan.Days);
        LastPaymentId = paymentId;
        if (Status == SubscriptionStatus.Expired)
        {
            Status = SubscriptionStatus.Active;
        }
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status != SubscriptionStatus.Active)
        {
            return;
        }

        Status = SubscriptionStatus.Cancelled;
        AutoRenew = false;
        CancelledAt = now;
    }

    /// <summary>Reply guarantee, applied by staff: more days at no charge.</summary>
    public void Extend(int days)
    {
        if (days is < 1 or > 60)
        {
            throw new ArgumentException("Extend by 1 to 60 days.", nameof(days));
        }

        EndsAt = EndsAt.AddDays(days);
        ExtendedDays += days;
        if (Status == SubscriptionStatus.Expired)
        {
            Status = SubscriptionStatus.Active;
        }
    }

    public void EndForRefund(DateTimeOffset now)
    {
        Status = SubscriptionStatus.Refunded;
        AutoRenew = false;
        EndsAt = now;
    }

    public void ExpireIfDue(DateTimeOffset now)
    {
        if (Status is SubscriptionStatus.Active or SubscriptionStatus.Cancelled && now >= EndsAt && !(AutoRenew && Status == SubscriptionStatus.Active))
        {
            Status = SubscriptionStatus.Expired;
        }
    }
}

/// <summary>A gateway webhook already handled. A replay (same event id) is acknowledged and ignored.</summary>
public sealed class ProcessedWebhook
{
    public string EventId { get; private set; } = default!;
    public string Type { get; private set; } = default!;
    public DateTimeOffset ReceivedAt { get; private set; }

    private ProcessedWebhook() { }

    public static ProcessedWebhook Create(string eventId, string type, DateTimeOffset now) => new() { EventId = eventId, Type = type, ReceivedAt = now };
}
