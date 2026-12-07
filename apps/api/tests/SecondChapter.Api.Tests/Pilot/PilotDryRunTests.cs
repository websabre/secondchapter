using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Auth;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Api.Tests.Profile;
using SecondChapter.Api.Tests.Verification;
using SecondChapter.Application.Abstractions;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Ops;
using SecondChapter.Infrastructure.Billing;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Ops;
using SecondChapter.Infrastructure.Persistence;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Pilot;

/// <summary>
/// M9 checkpoint, automated: 10 members go through the whole journey through the public API only (sign-up by OTP,
/// consent, identity, Clear-to-Match with a document and a human reviewer, profile and photo, filters, Today, like,
/// match, chat, payment, feedback, deletion). The funnel counts each step once and holds nothing personal; the
/// test alert reaches the alert channel; the daily health report is built. The same journey is run by hand by 10
/// internal people on staging (docs/ops/pilot-dry-run.md).
/// </summary>
[Collection(ApiCollection.Name)]
public class PilotDryRunTests(ApiFixture fixture)
{
    private sealed record Person(AuthTestClient Client, string Gender, Guid Id);

    [Fact]
    public async Task Ten_members_complete_sign_up_to_payment_and_deletion()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0);
        var tag = "pilot" + Guid.NewGuid().ToString("N")[..6];
        var before = await FunnelAsync(factory);
        var reviewer = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Reviewer), "203.0.113.90");
        var people = new List<Person>();

        // 1-3. Sign up, consent, identity, Clear-to-Match (document reviewed by a person), profile, photo, filters.
        for (var i = 0; i < 10; i++)
        {
            var gender = i % 2 == 0 ? "woman" : "man";
            var kit = new VerificationTestKit(fixture, factory);
            var c = new AuthTestClient(factory);
            var signedIn = await c.SignInAsync();
            Assert.True(signedIn.GetProperty("isNewMember").GetBoolean());
            (await c.ConsentAsync()).EnsureSuccessStatusCode();
            (await c.IdentityAsync($"19{80 + i}-03-1{i}", $"Pilot {i}", gender)).EnsureSuccessStatusCode();
            (await c.Http.PostAsJsonAsync("/v1/me/consents", new { purpose = "verification", version = 1, language = "en" })).EnsureSuccessStatusCode();
            (await c.Http.PostAsJsonAsync("/v1/verification/start", new { claim = "divorced" })).EnsureSuccessStatusCode();
            var session = await Json(await c.Http.PostAsync("/v1/verification/identity/session", null));
            (await c.Http.PostAsJsonAsync("/v1/verification/identity/complete", new { sessionId = session.GetProperty("sessionId").GetString(), fakeOutcome = "pass" })).EnsureSuccessStatusCode();
            var form = new MultipartFormDataContent { { new StringContent("decree"), "kind" } };
            var file = new ByteArrayContent(kit.Pdf());
            file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
            form.Add(file, "file", "decree.pdf");
            (await c.Http.PostAsync("/v1/verification/documents", form)).EnsureSuccessStatusCode();
            (await c.Http.PostAsync("/v1/verification/submit", null)).EnsureSuccessStatusCode();

            (await c.Http.PutAsJsonAsync("/v1/me/profile/details", new { familyName = "Pilot", city = "hyderabad", languages = new[] { "te", "en" }, community = tag })).EnsureSuccessStatusCode();
            (await c.Http.PutAsJsonAsync("/v1/me/profile/chapter-card", new
            {
                maritalStatus = "divorced", children = 0, livingArrangement = "alone", obligations = "under_10k", relocation = "within_state", nonNegotiables = new[] { "no_smoking" },
            })).EnsureSuccessStatusCode();
            (await c.Http.PutAsJsonAsync("/v1/me/profile/one-line", new { text = "Looking for a kind companion." })).EnsureSuccessStatusCode();
            Assert.Equal(JsonValueKind.Object, (await ProfileTests.UploadPhotoAsync(c, ProfileTests.JpegWithExif())).ValueKind);
            (await c.Http.PutAsJsonAsync("/v1/discovery/filters", new { city = "hyderabad", radiusKm = 25, ageMin = 30, ageMax = 60, children = "any", community = tag })).EnsureSuccessStatusCode();
            people.Add(new Person(c, gender, c.MemberId));
        }

        var mine = people.Select(p => p.Id).ToHashSet();
        var paymentIds = new List<Guid>();
        List<Guid> cases;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            cases = await scope.ServiceProvider.GetRequiredService<AppDbContext>().VerificationCases.Where(c => mine.Contains(c.MemberId)).Select(c => c.Id).ToListAsync();
        }

        Assert.Equal(10, cases.Count);
        foreach (var id in cases)
        {
            (await reviewer.PostAsync($"/admin/v1/verifications/{id}/claim", null)).EnsureSuccessStatusCode();
            (await reviewer.PostAsync($"/admin/v1/verifications/{id}/approve", null)).EnsureSuccessStatusCode();
        }

        // 4-6. Today, a mutual like, a match and a first message each way; then a payment each.
        for (var pair = 0; pair < 5; pair++)
        {
            var (woman, man) = (people[2 * pair], people[2 * pair + 1]);
            var today = await woman.Client.Http.GetFromJsonAsync<JsonElement>("/v1/discovery/today");
            var seen = today.EnumerateArray().Select(x => x.GetProperty("memberId").GetGuid()).ToList();
            Assert.Equal(5, seen.Count); // all five men, and nobody else (strict, mutual filters)
            Assert.Equal("sent", (await Json(await woman.Client.Http.PostAsync($"/v1/discovery/{man.Id}/like", null))).GetProperty("status").GetString());
            var liked = await Json(await man.Client.Http.PostAsync($"/v1/discovery/{woman.Id}/like", null));
            Assert.Equal("matched", liked.GetProperty("status").GetString());
            var matchId = liked.GetProperty("matchId").GetGuid();
            (await woman.Client.Http.PostAsJsonAsync($"/v1/matches/{matchId}/messages", new { text = "Namaste, nice to meet you.", clientKey = "w" })).EnsureSuccessStatusCode();
            (await man.Client.Http.PostAsJsonAsync($"/v1/matches/{matchId}/messages", new { text = "Namaste! Likewise.", clientKey = "m" })).EnsureSuccessStatusCode();
            var history = await woman.Client.Http.GetFromJsonAsync<JsonElement>($"/v1/matches/{matchId}/messages");
            Assert.Equal(2, history.GetArrayLength());
        }

        foreach (var p in people)
        {
            var plans = await p.Client.Http.GetFromJsonAsync<JsonElement>("/v1/billing/plans");
            Assert.Equal(5, plans.GetProperty("liveMatchingProfiles").GetInt32() + 1); // four others not yet matched with, plus the match
            var req = new HttpRequestMessage(HttpMethod.Post, "/v1/billing/checkout") { Content = JsonContent.Create(new { plan = "plus_week", termsVersion = 2 }) };
            req.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
            var checkout = await Json(await p.Client.Http.SendAsync(req));
            var order = checkout.GetProperty("orderId").GetString()!;
            paymentIds.Add(checkout.GetProperty("paymentId").GetGuid());
            var pay = "pay_pilot_" + Guid.NewGuid().ToString("N");
            (await p.Client.Http.PostAsJsonAsync("/v1/billing/confirm", new
            {
                paymentId = checkout.GetProperty("paymentId").GetGuid(), gatewayPaymentId = pay,
                signature = RazorpaySignatures.Hmac(ApiFixture.RazorpayKeySecret, $"{order}|{pay}"),
            })).EnsureSuccessStatusCode();
            (await p.Client.Http.PostAsJsonAsync("/v1/feedback", new { rating = 4, text = "Easy to use.", contactMe = p.Gender == "woman" })).EnsureSuccessStatusCode();
        }

        // Funnel: each step counted once per person, and nothing personal stored.
        var after = await FunnelAsync(factory);
        foreach (var e in new[] { FunnelEvents.SignedUp, FunnelEvents.VerificationSubmitted, FunnelEvents.Verified, FunnelEvents.FirstMatch, FunnelEvents.FirstMessage, FunnelEvents.FirstPayment })
        {
            Assert.Equal(10, after.GetValueOrDefault(e) - before.GetValueOrDefault(e));
        }

        // Health report and test alert.
        var admin = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Admin), "203.0.113.91");
        var report = await Json(await admin.PostAsync("/admin/v1/ops/health-reports/run", null));
        Assert.True(report.GetProperty("report").GetProperty("plus_active").GetInt32() >= 10);
        Assert.DoesNotContain("Pilot 1", report.ToString());
        (await admin.PostAsync("/admin/v1/ops/test-alert", null)).EnsureSuccessStatusCode();
        var sink = factory.Services.GetRequiredService<RecordingAlertSink>();
        Assert.Contains(sink.Sent, a => a.Title == "Test alert");
        Assert.Contains(sink.Sent, a => a.Title == "Daily health report" && a.Text.Contains("first payment"));

        // 7. Every one of them deletes their account; nothing about them is left.
        foreach (var p in people)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await p.Client.Http.DeleteAsync("/v1/me")).StatusCode);
            await using var scope = factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<MemberDeletionJob>().RunAsync(p.Id);
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.Members.AnyAsync(m => mine.Contains(m.Id)));
            Assert.False(await db.Feedback.AnyAsync(f => f.MemberId != null && mine.Contains(f.MemberId.Value)));
            Assert.False(await db.Payments.AnyAsync(x => x.MemberId != null && mine.Contains(x.MemberId.Value)));
            // Accounting records stay, detached from anyone (owner decision 2026-12-05).
            Assert.Equal(10, await db.Payments.CountAsync(x => x.MemberId == null && x.DetachedAt != null && x.PaidAt != null && paymentIds.Contains(x.Id)));
            Assert.False(await db.Matches.AnyAsync(x => mine.Contains(x.MemberA) || mine.Contains(x.MemberB)));
        }

        Assert.Equal(after, await FunnelAsync(factory)); // aggregate counts stay; they identify no one
    }

    [Fact]
    public async Task Alerts_fire_on_otp_and_payment_failures_and_only_once_an_hour()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string> { ["Alerts:DiskPercentMax"] = "101" });
        await fixture.FlushRedisAsync();
        var counters = factory.Services.GetRequiredService<IOpsCounters>();
        for (var i = 0; i < 6; i++)
        {
            await counters.IncrementAsync(OpsCounterNames.OtpFailed);
            await counters.IncrementAsync(OpsCounterNames.PaymentFailed);
        }

        await counters.IncrementAsync(OpsCounterNames.OtpSent);
        await using var scope = factory.Services.CreateAsyncScope();
        var job = scope.ServiceProvider.GetRequiredService<AlertsJob>();
        var found = await job.RunAsync();
        Assert.Contains(found, a => a.Key == "otp-failures" && a.Severity == "critical");
        Assert.Contains(found, a => a.Key == "payment-failures");

        var sink = factory.Services.GetRequiredService<RecordingAlertSink>();
        var sentFirst = sink.Sent.Count(a => a.Key == "otp-failures");
        await job.RunAsync();
        Assert.Equal(sentFirst, sink.Sent.Count(a => a.Key == "otp-failures")); // de-duplicated for an hour
        Assert.DoesNotContain(sink.Sent, a => a.Text.Contains("+91"));
    }

    [Fact]
    public async Task The_feedback_prompt_waits_three_days_then_asks_at_most_monthly()
    {
        await using var factory = fixture.CreateFactory();
        var me = await new Matching.Members(factory).CreateAsync("hyderabad", 44, Domain.Members.Gender.Woman);
        Assert.False((await me.Http.GetFromJsonAsync<JsonElement>("/v1/feedback/prompt")).GetProperty("show").GetBoolean());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Members.Where(m => m.Id == me.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.CreatedAt, DateTimeOffset.UtcNow.AddDays(-5)));
        }

        Assert.True((await me.Http.GetFromJsonAsync<JsonElement>("/v1/feedback/prompt")).GetProperty("show").GetBoolean());
        (await me.Http.PostAsync("/v1/feedback/dismiss", null)).EnsureSuccessStatusCode();
        Assert.False((await me.Http.GetFromJsonAsync<JsonElement>("/v1/feedback/prompt")).GetProperty("show").GetBoolean());
        Assert.Equal("validation_failed", await CodeOf(await me.Http.PostAsJsonAsync("/v1/feedback", new { rating = 9 })));

        (await me.Http.PostAsJsonAsync("/v1/feedback", new { rating = 2, text = "Too few people in my city.", contactMe = false })).EnsureSuccessStatusCode();
        await using var s2 = factory.Services.CreateAsyncScope();
        var row = await s2.ServiceProvider.GetRequiredService<AppDbContext>().Feedback.OrderByDescending(f => f.CreatedAt).FirstAsync();
        Assert.Null(row.MemberId); // anonymous unless the member asks to be contacted
        Assert.Equal("general", row.Context);
    }

    private static async Task<Dictionary<string, int>> FunnelAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().FunnelDays.AsNoTracking()
            .GroupBy(f => f.Event).Select(g => new { g.Key, Sum = g.Sum(x => x.Count) }).ToDictionaryAsync(x => x.Key, x => x.Sum);
    }
}
