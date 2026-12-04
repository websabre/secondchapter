using System.Text.Json;
using SecondChapter.Domain.Billing;
using SecondChapter.Infrastructure.Billing;

namespace SecondChapter.UnitTests.Billing;

public class BillingRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 6, 0, 0, TimeSpan.Zero);
    private static readonly Plan Week = new("plus_week", 7, false, 9900);
    private static readonly Plan Month = new("plus_month", 30, true, 39900);

    [Fact]
    public void A_payment_is_activated_once_only()
    {
        var p = Payment.Create(Guid.NewGuid(), Week, "k", Now);
        Assert.True(p.MarkPaid("pay_1", Now));
        Assert.False(p.MarkPaid("pay_1", Now));
        Assert.False(p.MarkPaid("pay_2", Now));
        Assert.Equal("pay_1", p.GatewayPaymentId);
    }

    [Fact]
    public void A_failure_after_payment_is_ignored()
    {
        var p = Payment.Create(Guid.NewGuid(), Week, "k", Now);
        p.MarkPaid("pay_1", Now);
        p.MarkFailed("late failure event");
        Assert.Equal(PaymentStatus.Paid, p.Status);
    }

    [Fact]
    public void Refunds_add_up_to_the_amount_and_no_further()
    {
        var p = Payment.Create(Guid.NewGuid(), Week, "k", Now);
        Assert.Throws<InvalidOperationException>(() => p.RecordRefund(100));
        p.MarkPaid("pay_1", Now);
        p.RecordRefund(4900);
        Assert.Equal(PaymentStatus.PartiallyRefunded, p.Status);
        Assert.Throws<ArgumentException>(() => p.RecordRefund(5001)); // 9900 - 4900 = 5000 left
        Assert.Throws<ArgumentException>(() => p.RecordRefund(0));
        p.RecordRefund(5000);
        Assert.Equal(PaymentStatus.Refunded, p.Status);
    }

    [Fact]
    public void Cancel_keeps_the_paid_days_and_stops_renewal()
    {
        var s = Subscription.Start(Guid.NewGuid(), Month, Guid.NewGuid(), "sub_1", Now);
        s.Cancel(Now.AddDays(3));
        Assert.Equal(SubscriptionStatus.Cancelled, s.Status);
        Assert.False(s.AutoRenew);
        Assert.True(s.IsActive(Now.AddDays(29)));
        Assert.False(s.IsActive(Now.AddDays(30)));
        s.ExpireIfDue(Now.AddDays(30));
        Assert.Equal(SubscriptionStatus.Expired, s.Status);
    }

    [Fact]
    public void Renewal_extends_from_the_current_end_and_an_extension_is_bounded()
    {
        var s = Subscription.Start(Guid.NewGuid(), Month, Guid.NewGuid(), "sub_1", Now);
        s.Renew(Month, Guid.NewGuid(), Now.AddDays(29));
        Assert.Equal(Now.AddDays(60), s.EndsAt);
        Assert.Throws<ArgumentException>(() => s.Extend(0));
        Assert.Throws<ArgumentException>(() => s.Extend(61));
        s.Extend(7);
        Assert.Equal(Now.AddDays(67), s.EndsAt);
        Assert.Equal(7, s.ExtendedDays);
    }

    [Fact]
    public void A_refund_ends_access_at_once()
    {
        var s = Subscription.Start(Guid.NewGuid(), Week, Guid.NewGuid(), null, Now);
        s.EndForRefund(Now.AddDays(1));
        Assert.False(s.IsActive(Now.AddDays(1)));
        Assert.Equal(SubscriptionStatus.Refunded, s.Status);
    }

    [Fact]
    public void Checkout_signatures_follow_the_gateway_formats()
    {
        var order = RazorpaySignatures.Checkout("s", "order_1", null, "pay_1");
        Assert.Equal(RazorpaySignatures.Hmac("s", "order_1|pay_1"), order);
        var sub = RazorpaySignatures.Checkout("s", null, "sub_1", "pay_1");
        Assert.Equal(RazorpaySignatures.Hmac("s", "pay_1|sub_1"), sub);
        Assert.True(RazorpaySignatures.Equal(order, order.ToUpperInvariant()));
        Assert.False(RazorpaySignatures.Equal(order, null));
        Assert.False(RazorpaySignatures.Equal(order, sub));
    }

    [Fact]
    public void A_webhook_is_parsed_only_with_a_valid_signature_and_a_replay_has_a_stable_id()
    {
        var body = JsonSerializer.Serialize(new
        {
            @event = "payment.captured",
            payload = new { payment = new { entity = new { id = "pay_1", order_id = "order_1" } } },
        });
        Assert.Null(RazorpaySignatures.Parse("w", body, "bad", "evt_1"));
        Assert.Null(RazorpaySignatures.Parse("", body, RazorpaySignatures.Hmac("", body), "evt_1"));

        var sig = RazorpaySignatures.Hmac("w", body);
        var parsed = RazorpaySignatures.Parse("w", body, sig, "evt_1")!;
        Assert.Equal(("evt_1", "payment.captured", "order_1", "pay_1"), (parsed.EventId, parsed.Type, parsed.OrderId, parsed.PaymentId));
        Assert.Equal(RazorpaySignatures.Parse("w", body, sig, null)!.EventId, RazorpaySignatures.Parse("w", body, sig, "")!.EventId);
    }

    [Fact]
    public void A_renewal_reminder_is_due_once_per_period_and_only_while_renewing()
    {
        var s = Subscription.Start(Guid.NewGuid(), Month, Guid.NewGuid(), "sub_1", Now);
        var window = TimeSpan.FromDays(3);
        Assert.False(s.NeedsRenewalReminder(Now, window)); // 30 days away
        var near = Now.AddDays(28);
        Assert.True(s.NeedsRenewalReminder(near, window));
        s.MarkRenewalReminded();
        Assert.False(s.NeedsRenewalReminder(near, window)); // already told for this period
        s.Renew(Month, Guid.NewGuid(), Now.AddDays(30));
        Assert.True(s.NeedsRenewalReminder(Now.AddDays(58), window)); // the next period is announced again
        s.Cancel(Now.AddDays(58));
        Assert.False(s.NeedsRenewalReminder(Now.AddDays(58), window)); // stopped: nothing will be charged

        var week = Subscription.Start(Guid.NewGuid(), Week, Guid.NewGuid(), null, Now);
        Assert.False(week.NeedsRenewalReminder(Now.AddDays(6), window)); // one-off plans never renew
    }

    [Fact]
    public void A_payment_records_the_terms_version_seen()
    {
        Assert.Equal(2, Payment.Create(Guid.NewGuid(), Month, "k", Now, termsVersion: 2).TermsVersion);
    }
}
