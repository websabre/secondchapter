using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Api.Tests.Matching;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Billing;
using SecondChapter.Domain.Members;
using SecondChapter.Infrastructure.Billing;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;
using SecondChapter.Tests.Apple;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Billing;

/// <summary>iOS-2: Apple in-app purchase. Verify, restore, server notifications, and what the server must not do for Apple.</summary>
[Collection(ApiCollection.Name)]
public sealed class AppleBillingTests(ApiFixture fixture) : IDisposable
{
    private const string MonthProduct = "com.secondchapter.app.plus.month";
    private const string WeekProduct = "com.secondchapter.app.plus.week";
    private readonly AppleTestSigner _apple = new();

    public void Dispose() => _apple.Dispose();

    private WebApplicationFactory<Program> Factory(bool enabled = true, int internalPort = 8081) => fixture.CreateFactory(internalPort: internalPort, settings: new Dictionary<string, string>
    {
        ["AppleStore:Enabled"] = enabled ? "true" : "false",
        ["AppleStore:Products:plus_month"] = MonthProduct,
        ["AppleStore:Products:plus_week"] = WeekProduct,
        ["AppleStore:ExtraRootCertificates:0"] = _apple.RootBase64,
    });

    private static string NewId() => "2000" + Random.Shared.NextInt64(100_000_000_000, 999_999_999_999);

    private string Month(Guid? account, string id, DateTimeOffset expires, string original = "", string environment = "Sandbox", DateTimeOffset? revoked = null) =>
        _apple.Sign(AppleTestSigner.Transaction(id, MonthProduct, account, DateTimeOffset.UtcNow.AddMinutes(-1), expires, original, environment,
            price: 399000, revoked: revoked));

    private static Task<HttpResponseMessage> VerifyAsync(Members.TestMember m, string signed) =>
        m.Http.PostAsJsonAsync("/v1/billing/apple/verify", new { signedTransaction = signed, termsVersion = 1 });

    private static Task<HttpResponseMessage> NotifyAsync(HttpClient http, string signedPayload) =>
        http.PostAsJsonAsync("/v1/billing/apple/notifications", new { signedPayload });

    private static async Task<List<Payment>> PaymentsAsync(WebApplicationFactory<Program> f, string originalTransactionId)
    {
        await using var scope = f.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Payments.AsNoTracking()
            .Where(p => p.GatewaySubscriptionId == originalTransactionId).ToListAsync();
    }

    private static async Task<Subscription> SubAsync(WebApplicationFactory<Program> f, string originalTransactionId)
    {
        await using var scope = f.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Subscriptions.AsNoTracking()
            .SingleAsync(s => s.GatewaySubscriptionId == originalTransactionId);
    }

    [Fact]
    public async Task A_purchase_opens_plus_until_apples_date_once_however_often_it_is_sent()
    {
        await using var factory = Factory();
        var me = await new Members(factory).CreateAsync("hyderabad", 44, Gender.Woman);
        var id = NewId();
        var expires = DateTimeOffset.UtcNow.AddDays(31).AddMilliseconds(-DateTimeOffset.UtcNow.Millisecond);
        var signed = Month(me.Id, id, expires);

        var screen = await Json(await VerifyAsync(me, signed));
        var current = screen.GetProperty("current");
        Assert.Equal("app_store", current.GetProperty("store").GetString());
        Assert.Equal("plus_month", current.GetProperty("planCode").GetString());
        Assert.Equal(expires.ToUnixTimeMilliseconds(), current.GetProperty("endsAt").GetDateTimeOffset().ToUnixTimeMilliseconds());
        Assert.Equal(JsonValueKind.Null, current.GetProperty("nextRenewalPaise").ValueKind); // Apple's price, not ours

        Assert.Equal(HttpStatusCode.OK, (await VerifyAsync(me, signed)).StatusCode); // restore, or a retry
        var payment = Assert.Single(await PaymentsAsync(factory, id));
        Assert.Equal(PaymentStore.AppStore, payment.Store);
        Assert.Equal("Sandbox", payment.StoreEnvironment);
        Assert.Equal(0, payment.AmountPaise); // TestFlight and App Review: no money moved
        Assert.Equal(PaymentStatus.Paid, payment.Status);
    }

    [Fact]
    public async Task A_week_pass_runs_seven_days_from_the_purchase()
    {
        await using var factory = Factory();
        var me = await new Members(factory).CreateAsync("hyderabad", 44, Gender.Woman);
        var bought = DateTimeOffset.UtcNow.AddMinutes(-2);
        var id = NewId();
        var signed = _apple.Sign(AppleTestSigner.Transaction(id, WeekProduct, me.Id, bought));
        var current = (await Json(await VerifyAsync(me, signed))).GetProperty("current");
        Assert.Equal("plus_week", current.GetProperty("planCode").GetString());
        Assert.False(current.GetProperty("autoRenew").GetBoolean());
        Assert.Equal(bought.AddDays(7).ToUnixTimeMilliseconds(), current.GetProperty("endsAt").GetDateTimeOffset().ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task A_purchase_made_for_another_account_is_never_moved_here()
    {
        await using var factory = Factory();
        var members = new Members(factory);
        var me = await members.CreateAsync("hyderabad", 44, Gender.Woman);
        var other = await members.CreateAsync("hyderabad", 45, Gender.Woman);
        var id = NewId();
        Assert.Equal("purchase_other_account", await CodeOf(await VerifyAsync(me, Month(other.Id, id, DateTimeOffset.UtcNow.AddDays(30)))));
        Assert.Equal("purchase_other_account", await CodeOf(await VerifyAsync(me, Month(null, NewId(), DateTimeOffset.UtcNow.AddDays(30)))));
        Assert.Empty(await PaymentsAsync(factory, id));
    }

    [Fact]
    public async Task Anything_not_signed_by_apple_or_not_for_this_app_is_refused()
    {
        await using var factory = Factory();
        var me = await new Members(factory).CreateAsync("hyderabad", 44, Gender.Woman);
        using var stranger = new AppleTestSigner(name: "Stranger");
        var forged = stranger.Sign(AppleTestSigner.Transaction(NewId(), MonthProduct, me.Id, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30)));
        var otherApp = _apple.Sign(AppleTestSigner.Transaction(NewId(), MonthProduct, me.Id, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
            bundleId: "com.example.other"));
        var unknownProduct = _apple.Sign(AppleTestSigner.Transaction(NewId(), "com.secondchapter.app.coins", me.Id, DateTimeOffset.UtcNow));

        foreach (var signed in new[] { forged, otherApp, unknownProduct, "garbage" })
        {
            var r = await VerifyAsync(me, signed);
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            Assert.Equal("payment_unverified", await CodeOf(r));
        }

        Assert.Equal(JsonValueKind.Null, (await me.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans")).GetProperty("current").ValueKind);
    }

    [Fact]
    public async Task Sandbox_purchases_can_be_switched_off_and_xcode_ones_never_reach_production()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string>
        {
            ["AppleStore:Enabled"] = "true",
            ["AppleStore:AcceptSandbox"] = "false",
            ["AppleStore:Products:plus_month"] = MonthProduct,
            ["AppleStore:ExtraRootCertificates:0"] = _apple.RootBase64,
        });
        var me = await new Members(factory).CreateAsync("hyderabad", 44, Gender.Woman);
        Assert.Equal("payment_unverified", await CodeOf(await VerifyAsync(me, Month(me.Id, NewId(), DateTimeOffset.UtcNow.AddDays(30)))));
        Assert.Equal(HttpStatusCode.OK, (await VerifyAsync(me, Month(me.Id, NewId(), DateTimeOffset.UtcNow.AddDays(30), environment: "Xcode"))).StatusCode);
    }

    [Fact]
    public async Task While_apple_purchase_is_off_ios_has_nothing_to_buy()
    {
        await using var factory = Factory(enabled: false);
        var me = await new Members(factory).CreateAsync("hyderabad", 44, Gender.Woman);
        var plans = await me.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans");
        Assert.All(plans.GetProperty("plans").EnumerateArray(), p => Assert.Equal(JsonValueKind.Null, p.GetProperty("appleProductId").ValueKind));
        Assert.Equal("plans_unavailable", await CodeOf(await VerifyAsync(me, Month(me.Id, NewId(), DateTimeOffset.UtcNow.AddDays(30)))));
        Assert.Equal(HttpStatusCode.NotFound, (await NotifyAsync(factory.CreateClient(), "x.y.z")).StatusCode);

        await using var on = Factory();
        var me2 = await new Members(on).CreateAsync("hyderabad", 44, Gender.Woman);
        var month = (await me2.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans")).GetProperty("plans").EnumerateArray()
            .Single(p => p.GetProperty("code").GetString() == "plus_month");
        Assert.Equal(MonthProduct, month.GetProperty("appleProductId").GetString());
    }

    [Fact]
    public async Task Renewals_arrive_by_notification_once_each()
    {
        await using var factory = Factory();
        var me = await new Members(factory).CreateAsync("hyderabad", 44, Gender.Woman);
        var original = NewId();
        await VerifyAsync(me, Month(me.Id, original, DateTimeOffset.UtcNow.AddDays(30)));

        var renewedUntil = DateTimeOffset.UtcNow.AddDays(60);
        var renewal = Month(me.Id, NewId(), renewedUntil, original);
        var uuid = Guid.NewGuid().ToString();
        var http = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await NotifyAsync(http, _apple.Notification("DID_RENEW", null, renewal, uuid))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await NotifyAsync(http, _apple.Notification("DID_RENEW", null, renewal, uuid))).StatusCode); // replay
        Assert.Equal(HttpStatusCode.OK, (await NotifyAsync(http, _apple.Notification("DID_RENEW", null, renewal, Guid.NewGuid().ToString()))).StatusCode);

        Assert.Equal(2, (await PaymentsAsync(factory, original)).Count);
        var sub = await SubAsync(factory, original);
        Assert.Equal(renewedUntil.ToUnixTimeMilliseconds(), sub.EndsAt.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task A_notification_not_signed_by_apple_changes_nothing()
    {
        await using var factory = Factory();
        var me = await new Members(factory).CreateAsync("hyderabad", 44, Gender.Woman);
        var original = NewId();
        await VerifyAsync(me, Month(me.Id, original, DateTimeOffset.UtcNow.AddDays(30)));
        using var stranger = new AppleTestSigner(name: "Stranger");
        var forged = stranger.Notification("REFUND", null, stranger.Sign(AppleTestSigner.Transaction(original, MonthProduct, me.Id, DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddDays(30), revoked: DateTimeOffset.UtcNow)), Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.BadRequest, (await NotifyAsync(factory.CreateClient(), forged)).StatusCode);
        Assert.Equal(SubscriptionStatus.Active, (await SubAsync(factory, original)).Status);
    }

    [Fact]
    public async Task Turning_renewal_off_in_apples_settings_keeps_the_paid_days()
    {
        await using var factory = Factory();
        var me = await new Members(factory).CreateAsync("hyderabad", 44, Gender.Woman);
        var original = NewId();
        var signed = Month(me.Id, original, DateTimeOffset.UtcNow.AddDays(30));
        await VerifyAsync(me, signed);
        var http = factory.CreateClient();

        await NotifyAsync(http, _apple.Notification("DID_CHANGE_RENEWAL_STATUS", "AUTO_RENEW_DISABLED", signed, Guid.NewGuid().ToString()));
        var current = (await me.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans")).GetProperty("current");
        Assert.Equal("cancelled", current.GetProperty("status").GetString());
        Assert.False(current.GetProperty("autoRenew").GetBoolean());

        await NotifyAsync(http, _apple.Notification("DID_CHANGE_RENEWAL_STATUS", "AUTO_RENEW_ENABLED", signed, Guid.NewGuid().ToString()));
        Assert.Equal(SubscriptionStatus.Active, (await SubAsync(factory, original)).Status);

        await NotifyAsync(http, _apple.Notification("EXPIRED", "VOLUNTARY", signed, Guid.NewGuid().ToString()));
        var ended = await SubAsync(factory, original);
        Assert.False(ended.AutoRenew);
        Assert.True(ended.IsActive(DateTimeOffset.UtcNow)); // Apple's notice comes early in tests; the paid days still run
    }

    [Fact]
    public async Task An_apple_refund_ends_the_plan_and_marks_the_payment_refunded()
    {
        await using var factory = Factory();
        var me = await new Members(factory).CreateAsync("hyderabad", 44, Gender.Woman);
        var original = NewId();
        var expires = DateTimeOffset.UtcNow.AddDays(30);
        await VerifyAsync(me, Month(me.Id, original, expires));

        var refunded = Month(me.Id, original, expires, revoked: DateTimeOffset.UtcNow);
        Assert.Equal(HttpStatusCode.OK, (await NotifyAsync(factory.CreateClient(), _apple.Notification("REFUND", null, refunded, Guid.NewGuid().ToString()))).StatusCode);

        Assert.Equal(PaymentStatus.Refunded, Assert.Single(await PaymentsAsync(factory, original)).Status);
        Assert.Equal(SubscriptionStatus.Refunded, (await SubAsync(factory, original)).Status);
        Assert.Equal(JsonValueKind.Null, (await me.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans")).GetProperty("current").ValueKind);
    }

    [Fact]
    public async Task The_server_never_cancels_or_refunds_an_apple_plan_itself()
    {
        await using var factory = Factory(internalPort: 0);
        var me = await new Members(factory).CreateAsync("hyderabad", 44, Gender.Woman);
        var original = NewId();
        await VerifyAsync(me, Month(me.Id, original, DateTimeOffset.UtcNow.AddDays(30)));
        var gateway = factory.Services.GetRequiredService<FakePaymentGateway>();

        // One-tap cancel is for Razorpay plans; an App Store plan is cancelled in Apple's settings.
        Assert.Equal(HttpStatusCode.OK, (await me.Http.PostAsync("/v1/billing/cancel", null)).StatusCode);
        Assert.Equal(SubscriptionStatus.Active, (await SubAsync(factory, original)).Status);
        Assert.DoesNotContain(original, gateway.Cancelled);

        var admin = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Admin), "203.0.113.81");
        var payment = Assert.Single(await PaymentsAsync(factory, original));
        Assert.Equal("refund_by_apple", await CodeOf(await admin.PostAsJsonAsync($"/admin/v1/billing/payments/{payment.Id}/refund", new { reason = "test" })));
        Assert.DoesNotContain(gateway.Refunds, r => r.PaymentId == original);

        var list = await admin.GetFromJsonAsync<JsonElement>($"/admin/v1/billing/payments?memberId={me.Id}");
        var row = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal("app_store", row.GetProperty("store").GetString());
        Assert.Equal("Sandbox", row.GetProperty("storeEnvironment").GetString());

        // Staff can still add days (reply guarantee).
        var sub = await SubAsync(factory, original);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync($"/admin/v1/billing/subscriptions/{sub.Id}/extend", new { days = 7, reason = "reply guarantee" })).StatusCode);
    }

    [Fact]
    public async Task Deleting_an_account_with_an_apple_plan_completes_and_a_later_renewal_is_kept_detached()
    {
        await using var factory = Factory();
        var me = await new Members(factory).CreateAsync("hyderabad", 44, Gender.Woman);
        var original = NewId();
        await VerifyAsync(me, Month(me.Id, original, DateTimeOffset.UtcNow.AddDays(30)));

        Assert.Equal(HttpStatusCode.Accepted, (await me.Http.DeleteAsync("/v1/me")).StatusCode);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<MemberDeletionJob>().RunAsync(me.Id); // must not try to cancel at Razorpay
        }

        Assert.DoesNotContain(original, factory.Services.GetRequiredService<FakePaymentGateway>().Cancelled);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.Members.AnyAsync(m => m.Id == me.Id));
        }

        // Apple renews anyway (only the member can cancel it): the money is recorded, detached, and opens nothing.
        var renewal = Month(me.Id, NewId(), DateTimeOffset.UtcNow.AddDays(60), original, environment: "Production");
        Assert.Equal(HttpStatusCode.OK, (await NotifyAsync(factory.CreateClient(), _apple.Notification("DID_RENEW", null, renewal, Guid.NewGuid().ToString()))).StatusCode);
        var payments = await PaymentsAsync(factory, original);
        Assert.All(payments, p => Assert.Null(p.MemberId));
        Assert.Contains(payments, p => p.StoreEnvironment == "Production" && p.AmountPaise == 39900);
    }
}
