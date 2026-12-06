using System.Net;
using System.Text.Json;
using SecondChapter.Application.Staff;

namespace SecondChapter.Admin.Tests;

[Collection(AdminCollection.Name)]
public class BillingPageTests(AdminFixture fx)
{
    private (Guid Payment, Guid Sub) Arrange()
    {
        var payment = Guid.NewGuid();
        var sub = Guid.NewGuid();
        fx.Api.Json("GET admin/v1/billing/payments", new
        {
            items = new[] { new { id = payment, memberId = Guid.NewGuid(), planCode = "plus_week", amountPaise = 9900L, refundedPaise = 0L, status = "paid",
                gatewayPaymentId = "pay_1", createdAt = DateTimeOffset.UtcNow, paidAt = DateTimeOffset.UtcNow, subscriptionId = sub } },
            page = 1, pageSize = 50, total = 1,
        });
        fx.Api.Json("GET admin/v1/billing/reply-guarantee", new[]
        {
            new { memberId = Guid.NewGuid(), memberName = "Ravi", subscriptionId = sub, planCode = "plus_week", startedAt = DateTimeOffset.UtcNow.AddDays(-15),
                  contactsMade = 3, replies = 0, lastPaymentId = payment, suggestedExtensionDays = 30 },
        });
        fx.Api.Json($"POST admin/v1/billing/payments/{payment}/refund", new { status = "partially_refunded", refundedPaise = 5000 });
        fx.Api.Json($"POST admin/v1/billing/subscriptions/{sub}/extend", new { });
        return (payment, sub);
    }

    [Fact]
    public async Task Admin_sees_payments_and_the_guarantee_report_and_can_refund_in_rupees()
    {
        var (payment, _) = Arrange();
        var (client, _) = await fx.SignedInAsync(StaffRoles.Admin);
        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/billing")).Content.ReadAsStringAsync());
        Assert.Contains("₹99.00", html);
        Assert.Contains("Ravi", html);
        Assert.Contains("value=\"30\"", html); // one more period of the monthly plan is pre-filled
        Assert.Contains("data-testid=\"refund\"", html);

        var post = await AdminFixture.PostBlazorFormAsync(client, "/billing", $"refund-{payment}",
            new() { ["PaymentId"] = payment.ToString(), ["Rupees"] = "50", ["Reason"] = "goodwill" });
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        using var body = JsonDocument.Parse(fx.Api.Requests.Last(r => r.Path == $"admin/v1/billing/payments/{payment}/refund").Body!);
        Assert.Equal(5000, body.RootElement.GetProperty("amountPaise").GetInt64());
    }

    [Fact]
    public async Task App_store_payments_show_the_store_and_no_refund_button()
    {
        var payment = Guid.NewGuid();
        fx.Api.Json("GET admin/v1/billing/payments", new
        {
            items = new[] { new { id = payment, memberId = Guid.NewGuid(), planCode = "plus_month", amountPaise = 0L, refundedPaise = 0L, status = "paid",
                gatewayPaymentId = "2000000123", createdAt = DateTimeOffset.UtcNow, paidAt = DateTimeOffset.UtcNow, subscriptionId = Guid.NewGuid(),
                store = "app_store", storeEnvironment = "Sandbox" } },
            page = 1, pageSize = 50, total = 1,
        });
        fx.Api.Json("GET admin/v1/billing/reply-guarantee", Array.Empty<object>());
        var (client, _) = await fx.SignedInAsync(StaffRoles.Admin);
        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/billing")).Content.ReadAsStringAsync());
        Assert.Contains("App Store (test, no money)", html);
        Assert.Contains("data-testid=\"refund-by-apple\"", html);
        Assert.DoesNotContain("data-testid=\"refund\"", html);
    }

    [Fact]
    public async Task Support_can_extend_but_sees_no_refund_button()
    {
        var (_, sub) = Arrange();
        var (client, _) = await fx.SignedInAsync(StaffRoles.Support);
        var html = await (await client.GetAsync("/billing")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("data-testid=\"refund\"", html);

        var post = await AdminFixture.PostBlazorFormAsync(client, "/billing", $"extend-{sub}",
            new() { ["SubscriptionId"] = sub.ToString(), ["Days"] = "7", ["Reason"] = "reply guarantee" });
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        using var body = JsonDocument.Parse(fx.Api.Requests.Last(r => r.Path == $"admin/v1/billing/subscriptions/{sub}/extend").Body!);
        Assert.Equal(7, body.RootElement.GetProperty("days").GetInt32());
    }

    [Fact]
    public async Task Reviewers_cannot_open_billing()
    {
        var (client, _) = await fx.SignedInAsync(StaffRoles.Reviewer);
        var res = await client.GetAsync("/billing");
        Assert.True(res.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Forbidden);
        Assert.DoesNotContain("Reply guarantee", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_payment_kept_after_deletion_shows_as_a_deleted_account()
    {
        fx.Api.Json("GET admin/v1/billing/payments", new
        {
            items = new[] { new { id = Guid.NewGuid(), memberId = (Guid?)null, planCode = "plus_month", amountPaise = 39900L, refundedPaise = 0L, status = "paid",
                gatewayPaymentId = "pay_2", createdAt = DateTimeOffset.UtcNow, paidAt = DateTimeOffset.UtcNow, subscriptionId = (Guid?)null } },
            page = 1, pageSize = 50, total = 1,
        });
        fx.Api.Json("GET admin/v1/billing/reply-guarantee", Array.Empty<object>());
        var (client, _) = await fx.SignedInAsync(StaffRoles.Admin);
        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/billing")).Content.ReadAsStringAsync());
        Assert.Contains("Deleted account", html);
        Assert.Contains("₹399.00", html);
    }
}
