using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Api.Tests.Matching;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Billing;
using SecondChapter.Domain.Members;
using SecondChapter.Infrastructure.Billing;
using SecondChapter.Infrastructure.Persistence;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Billing;

/// <summary>M7 checkpoint: test-mode payments succeed, fail and refund correctly; a replayed webhook does not
/// double-charge; no feature is paid that does not work.</summary>
[Collection(ApiCollection.Name)]
public class BillingTests(ApiFixture fixture)
{
    private static async Task<JsonElement> CheckoutAsync(Members.TestMember m, string plan, string? key = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/v1/billing/checkout") { Content = JsonContent.Create(new { plan, termsVersion = 1 }) };
        req.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString("N"));
        return await Json(await m.Http.SendAsync(req));
    }

    private static string Sign(string payload) => RazorpaySignatures.Hmac(ApiFixture.RazorpayKeySecret, payload);

    private static Task<HttpResponseMessage> ConfirmAsync(Members.TestMember m, JsonElement checkout, string paymentId, string? signature = null)
    {
        var order = checkout.GetProperty("orderId").GetString();
        var sub = checkout.GetProperty("subscriptionId").GetString();
        signature ??= Sign(order is not null ? $"{order}|{paymentId}" : $"{paymentId}|{sub}");
        return m.Http.PostAsJsonAsync("/v1/billing/confirm", new { paymentId = checkout.GetProperty("paymentId").GetGuid(), gatewayPaymentId = paymentId, signature });
    }

    private static Task<HttpResponseMessage> WebhookAsync(HttpClient http, object body, string eventId, string? signature = null)
    {
        var raw = JsonSerializer.Serialize(body);
        var req = new HttpRequestMessage(HttpMethod.Post, "/v1/billing/webhook") { Content = new StringContent(raw, Encoding.UTF8, "application/json") };
        req.Headers.Add("X-Razorpay-Signature", signature ?? RazorpaySignatures.Hmac(ApiFixture.RazorpayWebhookSecret, raw));
        req.Headers.Add("X-Razorpay-Event-Id", eventId);
        return http.SendAsync(req);
    }

    private static object Captured(string orderId, string paymentId) => new
    {
        entity = "event", @event = "payment.captured",
        payload = new { payment = new { entity = new { id = paymentId, order_id = orderId, status = "captured" } } },
    };

    private static async Task<List<Subscription>> SubsAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> f, Guid member)
    {
        await using var scope = f.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Subscriptions.AsNoTracking().Where(s => s.MemberId == member).ToListAsync();
    }

    [Fact]
    public async Task Plan_screen_shows_price_unlocks_and_live_matching_profiles_before_payment()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var tag = "b" + Guid.NewGuid().ToString("N")[..8];
        var me = await members.CreateAsync("warangal", 40, Gender.Woman, community: tag);
        for (var i = 0; i < 3; i++)
        {
            await members.CreateAsync("warangal", 41 + i, Gender.Man, community: tag);
        }

        await me.Http.PutAsJsonAsync("/v1/discovery/filters", new { city = "warangal", radiusKm = 25, ageMin = 30, ageMax = 55, children = "any", community = tag });
        var screen = await me.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans");

        Assert.True(screen.GetProperty("available").GetBoolean());
        Assert.Equal(3, screen.GetProperty("liveMatchingProfiles").GetInt32());
        var week = screen.GetProperty("plans").EnumerateArray().Single(p => p.GetProperty("code").GetString() == "plus_week");
        Assert.Equal(9900, week.GetProperty("pricePaise").GetInt64());
        Assert.Equal(["daily_suggestions_25", "reply_guarantee"], week.GetProperty("unlocks").EnumerateArray().Select(u => u.GetString()));
        Assert.Contains("chat_with_matches", screen.GetProperty("alwaysFree").EnumerateArray().Select(x => x.GetString()));
    }

    [Fact]
    public async Task A_test_mode_payment_succeeds_and_the_paid_feature_works()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var tag = "p" + Guid.NewGuid().ToString("N")[..8];
        var me = await members.CreateAsync("karimnagar", 40, Gender.Man, community: tag);
        for (var i = 0; i < 14; i++)
        {
            await members.CreateAsync("karimnagar", 35 + i % 10, Gender.Woman, community: tag);
        }

        await me.Http.PutAsJsonAsync("/v1/discovery/filters", new { city = "karimnagar", radiusKm = 25, ageMin = 25, ageMax = 60, children = "any", community = tag });
        Assert.Equal(10, (await me.Http.GetFromJsonAsync<JsonElement>("/v1/discovery/today")).GetArrayLength()); // free: 10

        var checkout = await CheckoutAsync(me, "plus_week");
        Assert.StartsWith("order_", checkout.GetProperty("orderId").GetString());
        Assert.Equal("payment_unverified", await CodeOf(await ConfirmAsync(me, checkout, "pay_1", signature: "forged")));
        Assert.Empty(await SubsAsync(factory, me.Id));

        var ok = await Json(await ConfirmAsync(me, checkout, "pay_ok_" + Guid.NewGuid().ToString("N")[..6]));
        Assert.Equal("plus_week", ok.GetProperty("current").GetProperty("planCode").GetString());

        // The unlock is real: changing filters recomputes today's list with the Plus limit.
        await me.Http.PutAsJsonAsync("/v1/discovery/filters", new { city = "karimnagar", radiusKm = 25, ageMin = 25, ageMax = 60, children = "any", community = tag });
        Assert.Equal(14, (await me.Http.GetFromJsonAsync<JsonElement>("/v1/discovery/today")).GetArrayLength()); // all 14 (limit 25)
    }

    [Fact]
    public async Task A_failed_payment_gives_nothing_and_a_bad_webhook_signature_is_ignored()
    {
        await using var factory = fixture.CreateFactory();
        var me = await new Members(factory).CreateAsync("hyderabad", 40, Gender.Man);
        var checkout = await CheckoutAsync(me, "plus_week");
        var order = checkout.GetProperty("orderId").GetString()!;
        var http = factory.CreateClient();

        Assert.Equal(HttpStatusCode.BadRequest, (await WebhookAsync(http, Captured(order, "pay_x"), "evt_forged", signature: "deadbeef")).StatusCode);
        var failed = new { entity = "event", @event = "payment.failed", payload = new { payment = new { entity = new { id = "pay_f", order_id = order, error_description = "UPI timed out" } } } };
        Assert.Equal(HttpStatusCode.OK, (await WebhookAsync(http, failed, "evt_fail_" + order)).StatusCode);

        Assert.Empty(await SubsAsync(factory, me.Id));
        await using var scope = factory.Services.CreateAsyncScope();
        var payment = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Payments.SingleAsync(p => p.GatewayOrderId == order);
        Assert.Equal(PaymentStatus.Failed, payment.Status);
    }

    [Fact]
    public async Task A_replayed_webhook_does_not_double_charge_or_double_extend()
    {
        await using var factory = fixture.CreateFactory();
        var me = await new Members(factory).CreateAsync("hyderabad", 41, Gender.Woman);
        var checkout = await CheckoutAsync(me, "plus_week");
        var order = checkout.GetProperty("orderId").GetString()!;
        var payId = "pay_" + Guid.NewGuid().ToString("N")[..10];
        var http = factory.CreateClient();

        await WebhookAsync(http, Captured(order, payId), "evt_1_" + payId);
        await WebhookAsync(http, Captured(order, payId), "evt_1_" + payId);   // exact replay
        await WebhookAsync(http, Captured(order, payId), "evt_2_" + payId);   // same payment, new event id
        await ConfirmAsync(me, checkout, payId);                               // and the app's own confirmation

        var subs = await SubsAsync(factory, me.Id);
        var sub = Assert.Single(subs);
        Assert.InRange((sub.EndsAt - sub.StartedAt).TotalDays, 6.99, 7.01);
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().Payments.CountAsync(p => p.MemberId == me.Id && p.Status == PaymentStatus.Paid));
    }

    [Fact]
    public async Task The_same_idempotency_key_never_creates_a_second_order()
    {
        await using var factory = fixture.CreateFactory();
        var me = await new Members(factory).CreateAsync("hyderabad", 42, Gender.Man);
        var a = await CheckoutAsync(me, "plus_week", "key-1");
        var b = await CheckoutAsync(me, "plus_week", "key-1");
        Assert.Equal(a.GetProperty("paymentId").GetGuid(), b.GetProperty("paymentId").GetGuid());

        var noKey = await me.Http.PostAsJsonAsync("/v1/billing/checkout", new { plan = "plus_week", termsVersion = 1 });
        Assert.Equal("idempotency_key_required", await CodeOf(noKey));
    }

    [Fact]
    public async Task Refunds_full_partial_and_a_gateway_refusal_records_nothing()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0);
        var me = await new Members(factory).CreateAsync("hyderabad", 43, Gender.Woman);
        var checkout = await CheckoutAsync(me, "plus_week");
        var payId = "pay_" + Guid.NewGuid().ToString("N")[..10];
        await ConfirmAsync(me, checkout, payId);
        var paymentId = checkout.GetProperty("paymentId").GetGuid();
        var admin = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Admin), "203.0.113.80");
        var gateway = factory.Services.GetRequiredService<FakePaymentGateway>();

        gateway.FailNextRefund = true;
        Assert.Equal("refund_failed", await CodeOf(await admin.PostAsJsonAsync($"/admin/v1/billing/payments/{paymentId}/refund", new { amountPaise = 5000 })));

        var partial = await Json(await admin.PostAsJsonAsync($"/admin/v1/billing/payments/{paymentId}/refund", new { amountPaise = 5000, reason = "goodwill" }));
        Assert.Equal("partially_refunded", partial.GetProperty("status").GetString());
        Assert.Equal("validation_failed", await CodeOf(await admin.PostAsJsonAsync($"/admin/v1/billing/payments/{paymentId}/refund", new { amountPaise = 999999 })));
        var full = await Json(await admin.PostAsJsonAsync($"/admin/v1/billing/payments/{paymentId}/refund", new { reason = "reply guarantee" }));
        Assert.Equal("refunded", full.GetProperty("status").GetString());

        Assert.Equal([5000L, 4900L], gateway.Refunds.Where(r => r.PaymentId == payId).Select(r => r.Paise));
        Assert.Equal(SubscriptionStatus.Refunded, Assert.Single(await SubsAsync(factory, me.Id)).Status);
        Assert.Contains(await fixture.AuditAsync("billing.refunded"), a => a.Entry.Target == $"payment:{paymentId}" && a.Ip == "203.0.113.80");
        var support = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Support));
        Assert.Equal(HttpStatusCode.Forbidden, (await support.PostAsJsonAsync($"/admin/v1/billing/payments/{paymentId}/refund", new { })).StatusCode);
    }

    [Fact]
    public async Task Monthly_subscription_renews_by_webhook_and_cancels_in_one_tap_keeping_paid_days()
    {
        await using var factory = fixture.CreateFactory();
        var me = await new Members(factory).CreateAsync("hyderabad", 44, Gender.Man);
        var checkout = await CheckoutAsync(me, "plus_month");
        var subId = checkout.GetProperty("subscriptionId").GetString()!;
        var http = factory.CreateClient();
        object Charged(string pay) => new
        {
            entity = "event", @event = "subscription.charged",
            payload = new { subscription = new { entity = new { id = subId } }, payment = new { entity = new { id = pay } } },
        };

        await WebhookAsync(http, Charged("pay_m1_" + subId), "evt_m1_" + subId);
        await WebhookAsync(http, Charged("pay_m2_" + subId), "evt_m2_" + subId);
        var sub = Assert.Single(await SubsAsync(factory, me.Id));
        Assert.InRange((sub.EndsAt - sub.StartedAt).TotalDays, 59.9, 60.1);

        var after = await Json(await me.Http.PostAsync("/v1/billing/cancel", null));
        Assert.Equal("cancelled", after.GetProperty("current").GetProperty("status").GetString());
        Assert.False(after.GetProperty("current").GetProperty("autoRenew").GetBoolean());
        Assert.Contains(subId, factory.Services.GetRequiredService<FakePaymentGateway>().Cancelled);
    }

    [Fact]
    public async Task With_flags_off_nothing_is_sold()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string> { ["Features:ExtraSuggestions"] = "false", ["Features:ReplyGuarantee"] = "false" });
        var me = await new Members(factory).CreateAsync("hyderabad", 45, Gender.Woman);
        var screen = await me.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans");
        Assert.False(screen.GetProperty("available").GetBoolean());
        Assert.Equal("plans_unavailable", (await CheckoutAsync(me, "plus_week")).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Reply_guarantee_needs_three_unanswered_contacts_suggests_one_more_period_and_applies_once()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0);
        var members = new Members(factory);
        var payer = await members.CreateAsync("vijayawada", 46, Gender.Man);
        var twoOnly = await members.CreateAsync("vijayawada", 47, Gender.Man);
        var silent = new List<Members.TestMember>();
        for (var i = 0; i < 3; i++)
        {
            silent.Add(await members.CreateAsync("vijayawada", 40 + i, Gender.Woman));
        }

        foreach (var (who, count) in new[] { (payer, 3), (twoOnly, 2) })
        {
            var checkout = await CheckoutAsync(who, "plus_week");
            await ConfirmAsync(who, checkout, "pay_g_" + Guid.NewGuid().ToString("N")[..8]);
            foreach (var s in silent.Take(count))
            {
                await who.Http.PostAsync($"/v1/discovery/{s.Id}/like", null);
            }
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ids = new[] { payer.Id, twoOnly.Id };
            await db.Subscriptions.Where(s => ids.Contains(s.MemberId)).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.StartedAt, DateTimeOffset.UtcNow.AddDays(-20)).SetProperty(x => x.EndsAt, DateTimeOffset.UtcNow.AddDays(5)));
            await db.Requests.Where(r => ids.Contains(r.FromMemberId)).ExecuteUpdateAsync(s => s.SetProperty(r => r.SentAt, DateTimeOffset.UtcNow.AddDays(-18)));
        }

        var support = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Support));
        var report = await support.GetFromJsonAsync<JsonElement>("/admin/v1/billing/reply-guarantee");
        Assert.DoesNotContain(report.EnumerateArray(), r => r.GetProperty("memberId").GetGuid() == twoOnly.Id); // two unanswered contacts are not enough
        var row = report.EnumerateArray().Single(r => r.GetProperty("memberId").GetGuid() == payer.Id);
        Assert.Equal(3, row.GetProperty("contactsMade").GetInt32());
        Assert.Equal(0, row.GetProperty("replies").GetInt32());
        Assert.Equal(7, row.GetProperty("suggestedExtensionDays").GetInt32()); // one more period of the plan paid for

        var before = Assert.Single(await SubsAsync(factory, payer.Id)).EndsAt;
        (await support.PostAsJsonAsync($"/admin/v1/billing/subscriptions/{row.GetProperty("subscriptionId").GetGuid()}/extend", new { days = 7, reason = "reply guarantee" }))
            .EnsureSuccessStatusCode();
        Assert.Equal(before.AddDays(7), Assert.Single(await SubsAsync(factory, payer.Id)).EndsAt, TimeSpan.FromSeconds(1));
        Assert.Contains(await fixture.AuditAsync("billing.extended"), a => a.Entry.Detail!.StartsWith("days=7"));

        report = await support.GetFromJsonAsync<JsonElement>("/admin/v1/billing/reply-guarantee");
        Assert.DoesNotContain(report.EnumerateArray(), r => r.GetProperty("memberId").GetGuid() == payer.Id); // once per paid period
    }
}
