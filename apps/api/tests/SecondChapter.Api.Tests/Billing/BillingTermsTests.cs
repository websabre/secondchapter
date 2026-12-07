using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Api.Tests.Matching;
using SecondChapter.Domain.Billing;
using SecondChapter.Domain.Members;
using SecondChapter.Infrastructure.Billing;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Billing;

/// <summary>
/// Owner decisions of 2026-12-04: prices include GST (₹399 a month, ₹99 a week); auto-renew by default with the terms
/// shown before payment and a stop at any time; Plus free for everyone during the pilot; deletion never leaves a renewal
/// running.
/// </summary>
[Collection(ApiCollection.Name)]
public class BillingTermsTests(ApiFixture fixture)
{
    private static Task<HttpResponseMessage> CheckoutAsync(Members.TestMember m, string plan, int? termsVersion)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/v1/billing/checkout") { Content = JsonContent.Create(new { plan, termsVersion }) };
        req.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        return m.Http.SendAsync(req);
    }

    private static async Task<JsonElement> BuyMonthAsync(Members.TestMember m)
    {
        var checkout = await Json(await CheckoutAsync(m, "plus_month", 2));
        var pay = "pay_t_" + Guid.NewGuid().ToString("N")[..10];
        var sub = checkout.GetProperty("subscriptionId").GetString();
        (await m.Http.PostAsJsonAsync("/v1/billing/confirm", new
        {
            paymentId = checkout.GetProperty("paymentId").GetGuid(), gatewayPaymentId = pay,
            signature = RazorpaySignatures.Hmac(ApiFixture.RazorpayKeySecret, $"{pay}|{sub}"),
        })).EnsureSuccessStatusCode();
        return checkout;
    }

    [Fact]
    public async Task The_plan_screen_carries_the_terms_and_checkout_needs_the_current_version()
    {
        await using var factory = fixture.CreateFactory();
        var me = await new Members(factory).CreateAsync("hyderabad", 41, Gender.Woman);
        var screen = await me.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans");
        Assert.True(screen.GetProperty("pricesIncludeGst").GetBoolean());
        Assert.Equal(2, screen.GetProperty("termsVersion").GetInt32());
        Assert.Equal(14, screen.GetProperty("replyGuaranteeDays").GetInt32());
        Assert.Equal(3, screen.GetProperty("replyGuaranteeMinContacts").GetInt32());
        Assert.Equal(3, screen.GetProperty("renewalReminderDays").GetInt32());
        var plans = screen.GetProperty("plans").EnumerateArray().ToDictionary(p => p.GetProperty("code").GetString()!);
        Assert.Equal(39900, plans["plus_month"].GetProperty("pricePaise").GetInt64());
        Assert.True(plans["plus_month"].GetProperty("recurring").GetBoolean());
        Assert.Equal(9900, plans["plus_week"].GetProperty("pricePaise").GetInt64());

        Assert.Equal("terms_changed", await CodeOf(await CheckoutAsync(me, "plus_week", null)));
        Assert.Equal("terms_changed", await CodeOf(await CheckoutAsync(me, "plus_week", 0)));
        // Version 2 (2026-12-07) added the iPhone rules: anyone shown version 1 sees the current terms before paying.
        Assert.Equal("terms_changed", await CodeOf(await CheckoutAsync(me, "plus_week", 1)));

        var checkout = await BuyMonthAsync(me);
        await using var scope = factory.Services.CreateAsyncScope();
        var payment = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Payments.SingleAsync(p => p.Id == checkout.GetProperty("paymentId").GetGuid());
        Assert.Equal(2, payment.TermsVersion);

        var current = (await me.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans")).GetProperty("current");
        Assert.True(current.GetProperty("autoRenew").GetBoolean());
        Assert.Equal(39900, current.GetProperty("nextRenewalPaise").GetInt64());
        Assert.Equal(current.GetProperty("endsAt").GetDateTimeOffset(), current.GetProperty("nextRenewalAt").GetDateTimeOffset());

        var stopped = await Json(await me.Http.PostAsync("/v1/billing/cancel", null));
        Assert.Equal(JsonValueKind.Null, stopped.GetProperty("current").GetProperty("nextRenewalAt").ValueKind); // nothing more will be charged
    }

    [Fact]
    public async Task Pilot_free_plus_gives_everyone_plus_and_closes_checkout()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string> { ["Features:FreePlusForAll"] = "true" });
        var members = new Members(factory);
        var woman = await members.CreateAsync("guntur", 38, Gender.Woman);
        var man = await members.CreateAsync("guntur", 40, Gender.Man);
        foreach (var m in new[] { woman, man })
        {
            var screen = await m.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans");
            Assert.True(screen.GetProperty("freePlusForAll").GetBoolean());
            Assert.False(screen.GetProperty("available").GetBoolean());
            Assert.Equal("plus_free_now", await CodeOf(await CheckoutAsync(m, "plus_week", 2)));
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var discovery = scope.ServiceProvider.GetRequiredService<SecondChapter.Api.Features.Matching.DiscoveryService>();
        Assert.Equal(25, await discovery.DailyLimitAsync(woman.Id, CancellationToken.None));
        Assert.Equal(25, await discovery.DailyLimitAsync(man.Id, CancellationToken.None));
    }

    [Theory]
    [InlineData("2100-01-31T18:30:00Z", true)] // a future end date is shown
    [InlineData("2001-01-31T18:30:00Z", false)] // a past one is not
    [InlineData("", false)] // unset, as the env examples ship
    public async Task The_pilot_end_date_is_shown_only_while_the_pilot_runs_and_it_is_ahead(string until, bool shown)
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string>
        {
            ["Features:FreePlusForAll"] = "true",
            ["Features:FreePlusUntil"] = until,
        });
        var m = await new Members(factory).CreateAsync("guntur", 38, Gender.Woman);
        var screen = await m.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans");
        if (shown)
        {
            Assert.Equal(DateTimeOffset.Parse(until, CultureInfo.InvariantCulture), screen.GetProperty("pilotEndsAt").GetDateTimeOffset());
        }
        else
        {
            Assert.Equal(JsonValueKind.Null, screen.GetProperty("pilotEndsAt").ValueKind);
        }
    }

    [Fact]
    public async Task Free_plus_carries_no_reply_guarantee_but_paid_plans_do()
    {
        await using var pilotFactory = fixture.CreateFactory(settings: new Dictionary<string, string> { ["Features:FreePlusForAll"] = "true" });
        var free = await new Members(pilotFactory).CreateAsync("guntur", 38, Gender.Woman);
        var pilot = await free.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans");
        foreach (var plan in pilot.GetProperty("plans").EnumerateArray())
        {
            var unlocks = plan.GetProperty("unlocks").EnumerateArray().Select(u => u.GetString()).ToList();
            Assert.Contains("daily_suggestions_25", unlocks);
            Assert.DoesNotContain("reply_guarantee", unlocks);
        }

        Assert.True(pilot.GetProperty("replyGuaranteeOnPaidPlans").GetBoolean()); // so the app can say it comes with paid plans

        await using var paidFactory = fixture.CreateFactory();
        var buyer = await new Members(paidFactory).CreateAsync("guntur", 40, Gender.Man);
        var selling = await buyer.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans");
        Assert.All(selling.GetProperty("plans").EnumerateArray(),
            p => Assert.Contains("reply_guarantee", p.GetProperty("unlocks").EnumerateArray().Select(u => u.GetString())));
    }

    [Fact]
    public async Task A_member_who_paid_keeps_the_reply_guarantee_when_free_plus_starts()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string> { ["Features:FreePlusForAll"] = "true" });
        var m = await new Members(factory).CreateAsync("guntur", 44, Gender.Woman);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            // Paid before the pilot began: checkout is closed now, so the plan is written directly.
            var db = scope.ServiceProvider.GetRequiredService<SecondChapter.Infrastructure.Persistence.AppDbContext>();
            var plan = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<SecondChapter.Infrastructure.Billing.BillingOptions>>().Value.Find("plus_month")!;
            db.Subscriptions.Add(SecondChapter.Domain.Billing.Subscription.Start(m.Id, plan, Guid.NewGuid(), "sub_test", DateTimeOffset.UtcNow.AddDays(-2)));
            await db.SaveChangesAsync();
        }

        var screen = await m.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans");
        Assert.Equal(JsonValueKind.Object, screen.GetProperty("current").ValueKind);
        Assert.All(screen.GetProperty("plans").EnumerateArray(),
            p => Assert.Contains("reply_guarantee", p.GetProperty("unlocks").EnumerateArray().Select(u => u.GetString())));
    }

    [Fact]
    public async Task No_pilot_end_date_once_the_pilot_is_off()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string> { ["Features:FreePlusUntil"] = "2100-01-31T18:30:00Z" });
        var m = await new Members(factory).CreateAsync("guntur", 38, Gender.Woman);
        var screen = await m.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans");
        Assert.False(screen.GetProperty("freePlusForAll").GetBoolean());
        Assert.Equal(JsonValueKind.Null, screen.GetProperty("pilotEndsAt").ValueKind);
    }

    [Fact]
    public async Task Deleting_an_account_stops_the_renewal_at_the_gateway()
    {
        await using var factory = fixture.CreateFactory();
        var me = await new Members(factory).CreateAsync("hyderabad", 50, Gender.Man);
        var checkout = await BuyMonthAsync(me);
        var gatewaySub = checkout.GetProperty("subscriptionId").GetString()!;

        (await me.Http.DeleteAsync("/v1/me")).EnsureSuccessStatusCode();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<MemberDeletionJob>().RunAsync(me.Id);
        }

        Assert.Contains(gatewaySub, factory.Services.GetRequiredService<FakePaymentGateway>().Cancelled);
        await using var check = factory.Services.CreateAsyncScope();
        Assert.False(await check.ServiceProvider.GetRequiredService<AppDbContext>().Subscriptions.AnyAsync(s => s.MemberId == me.Id));
    }

    [Fact]
    public async Task A_renewal_reminder_is_sent_once_three_days_before_and_opens_the_plan()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var renewing = await members.CreateAsync("hyderabad", 44, Gender.Woman);
        var stopped = await members.CreateAsync("hyderabad", 45, Gender.Woman);
        await BuyMonthAsync(renewing);
        await BuyMonthAsync(stopped);
        await stopped.Http.PostAsync("/v1/billing/cancel", null);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ids = new[] { renewing.Id, stopped.Id };
            await db.Subscriptions.Where(s => ids.Contains(s.MemberId)).ExecuteUpdateAsync(s => s.SetProperty(x => x.EndsAt, DateTimeOffset.UtcNow.AddDays(2)));
            var job = scope.ServiceProvider.GetRequiredService<RenewalReminderJob>();
            await job.RunAsync();
            await job.RunAsync(); // a second run must not repeat it
        }

        var notes = (await renewing.Http.GetFromJsonAsync<JsonElement>("/v1/notifications")).GetProperty("items").EnumerateArray()
            .Where(n => n.GetProperty("type").GetString() == "plan_renewing").ToList();
        var note = Assert.Single(notes);
        Assert.Equal("plan", note.GetProperty("targetType").GetString());
        var none = (await stopped.Http.GetFromJsonAsync<JsonElement>("/v1/notifications")).GetProperty("items").EnumerateArray()
            .Where(n => n.GetProperty("type").GetString() == "plan_renewing");
        Assert.Empty(none); // renewal stopped: nothing will be charged, so nothing to announce
    }
}
