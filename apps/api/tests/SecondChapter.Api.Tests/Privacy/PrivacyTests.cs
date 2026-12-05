using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Api.Tests.Matching;
using SecondChapter.Api.Tests.Verification;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Messaging;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Privacy;

/// <summary>M8: pause, consent records and withdrawal, the data export, retention and rate limits.</summary>
[Collection(ApiCollection.Name)]
public class PrivacyTests(ApiFixture fixture)
{
    [Fact]
    public async Task Pause_hides_the_member_and_stops_new_likes_but_keeps_matches_and_resume_brings_them_back()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var tag = "z" + Guid.NewGuid().ToString("N")[..8];
        var me = await members.CreateAsync("nizamabad", 40, Gender.Woman, community: tag);
        var other = await members.CreateAsync("nizamabad", 42, Gender.Man, community: tag);
        async Task<int> OtherSees()
        {
            await other.Http.PutAsJsonAsync("/v1/discovery/filters", new { city = "nizamabad", radiusKm = 25, ageMin = 30, ageMax = 55, children = "any", community = tag });
            return (await other.Http.GetFromJsonAsync<JsonElement>("/v1/discovery/today")).GetArrayLength();
        }

        Assert.Equal(1, await OtherSees());
        Assert.Equal("paused", (await Json(await me.Http.PostAsync("/v1/me/pause", null))).GetProperty("status").GetString());
        Assert.Equal(0, await OtherSees());
        Assert.Equal(0, (await me.Http.GetFromJsonAsync<JsonElement>("/v1/discovery/today")).GetArrayLength());
        Assert.Equal("account_paused", await CodeOf(await me.Http.PostAsync($"/v1/discovery/{other.Id}/like", null)));
        Assert.Equal(HttpStatusCode.OK, (await me.Http.GetAsync("/v1/matches")).StatusCode); // still signed in, matches still open

        Assert.Equal("active", (await Json(await me.Http.PostAsync("/v1/me/resume", null))).GetProperty("status").GetString());
        Assert.Equal(1, await OtherSees());
        Assert.Contains(await fixture.AuditAsync("member.paused"), a => a.Entry.Target == $"member:{me.Id}");
    }

    [Fact]
    public async Task Consents_are_listed_with_their_wording_and_withdrawing_verification_erases_the_documents()
    {
        await using var factory = fixture.CreateFactory();
        var kit = new VerificationTestKit(fixture, factory);
        await kit.SubmittedAsync();
        var m = kit.Member.Http;

        var list = await m.GetFromJsonAsync<JsonElement>("/v1/me/consents");
        Assert.Equal(["account", "verification"], list.EnumerateArray().Select(c => c.GetProperty("purpose").GetString()).Order());
        Assert.All(list.EnumerateArray(), c => Assert.False(string.IsNullOrWhiteSpace(c.GetProperty("text").GetString())));

        Assert.Equal("delete_account_instead", await CodeOf(await m.PostAsync("/v1/me/consents/account/withdraw", null)));

        List<string> keys;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            keys = await db.VerificationDocuments.Where(d => db.VerificationCases.Any(c => c.Id == d.CaseId && c.MemberId == kit.Member.MemberId))
                .Select(d => d.StorageKey).ToListAsync();
        }

        Assert.NotEmpty(keys);
        var after = await Json(await m.PostAsync("/v1/me/consents/verification/withdraw", null));
        Assert.True(after.ValueKind == JsonValueKind.Array, after.ToString());
        Assert.NotNull(after.EnumerateArray().Single(c => c.GetProperty("purpose").GetString() == "verification").GetProperty("withdrawnAt").GetString());
        Assert.Equal("not_started", (await m.GetFromJsonAsync<JsonElement>("/v1/me")).GetProperty("verification").GetProperty("status").GetString());
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<SecondChapter.Application.Abstractions.IDocumentStore>();
            foreach (var key in keys)
            {
                Assert.False(await store.ExistsAsync(key, CancellationToken.None));
            }
        }

        Assert.Contains(await fixture.AuditAsync("member.consent.withdrawn"), a => a.Entry.Detail == "purpose=verification");
    }

    [Fact]
    public async Task The_export_holds_my_own_data_only_and_is_limited_to_three_a_day()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var me = await members.CreateAsync("hyderabad", 45, Gender.Woman);
        var other = await members.CreateAsync("hyderabad", 46, Gender.Man);
        await other.Http.PostAsync($"/v1/discovery/{me.Id}/like", null);
        await me.Http.PostAsync($"/v1/discovery/{other.Id}/pass", null);
        var third = await members.CreateAsync("hyderabad", 47, Gender.Man);
        Guid matchId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var match = SecondChapter.Domain.Matching.Match.Create(me.Id, third.Id, DateTimeOffset.UtcNow);
            db.Matches.Add(match);
            await db.SaveChangesAsync();
            matchId = match.Id;
        }
        (await me.Http.PostAsJsonAsync($"/v1/matches/{matchId}/messages", new { text = "My own words", clientKey = "m1" })).EnsureSuccessStatusCode();
        (await third.Http.PostAsJsonAsync($"/v1/matches/{matchId}/messages", new { text = "Their private reply", clientKey = "t1" })).EnsureSuccessStatusCode();

        var res = await me.Http.GetAsync("/v1/me/export");
        Assert.Equal("no-store", res.Headers.CacheControl?.ToString());
        var raw = await res.Content.ReadAsStringAsync();
        var export = JsonDocument.Parse(raw).RootElement;
        Assert.Equal(me.Id, export.GetProperty("memberId").GetGuid());
        Assert.Equal(me.Name, export.GetProperty("identity").GetProperty("name").GetString());
        Assert.Equal(2, export.GetProperty("formatVersion").GetInt32());
        var received = Assert.Single(export.GetProperty("requestsReceived").EnumerateArray());
        Assert.Equal("like", received.GetProperty("kind").GetString());
        Assert.False(received.TryGetProperty("from", out _)); // who sent it is the other member's data
        Assert.Contains(export.GetProperty("notIncluded").EnumerateArray(), x => x.GetString()!.Contains("moderation", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(other.Name, raw);
        Assert.DoesNotContain(other.Id.ToString(), raw);
        Assert.Equal(matchId, Assert.Single(export.GetProperty("matches").EnumerateArray()).GetProperty("matchRef").GetGuid());
        Assert.Equal("My own words", Assert.Single(export.GetProperty("myMessages").EnumerateArray()).GetProperty("text").GetString());
        Assert.DoesNotContain("Their private reply", raw);
        Assert.DoesNotContain(third.Name, raw);
        Assert.DoesNotContain(third.Id.ToString(), raw);

        await me.Http.GetAsync("/v1/me/export");
        await me.Http.GetAsync("/v1/me/export");
        Assert.Equal(HttpStatusCode.TooManyRequests, (await me.Http.GetAsync("/v1/me/export")).StatusCode);
    }

    [Fact]
    public async Task Chat_sends_and_every_member_call_are_rate_limited()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string>
        {
            ["RateLimits:member-chat-send"] = "3",
            ["RateLimits:MemberPerMinute"] = "12",
        });
        var members = new Members(factory);
        var a = await members.CreateAsync("hyderabad", 40, Gender.Woman);
        var b = await members.CreateAsync("hyderabad", 41, Gender.Man);
        Guid matchId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var match = SecondChapter.Domain.Matching.Match.Create(a.Id, b.Id, DateTimeOffset.UtcNow);
            db.Matches.Add(match);
            await db.SaveChangesAsync();
            matchId = match.Id;
        }

        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
        {
            codes.Add((await a.Http.PostAsJsonAsync($"/v1/matches/{matchId}/messages", new { text = $"hello {i}", clientKey = $"k{i}" })).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, codes[^1]);
        Assert.Equal(3, codes.Count(c => c == HttpStatusCode.OK || c == HttpStatusCode.Created));

        // Global per-member limit: b is limited on its own, a's use doesn't count against b.
        var bCodes = new List<HttpStatusCode>();
        for (var i = 0; i < 14; i++)
        {
            bCodes.Add((await b.Http.GetAsync("/v1/notifications/unread-count")).StatusCode);
        }

        Assert.Equal(12, bCodes.Count(c => c == HttpStatusCode.OK));
        Assert.Equal("rate_limited", await CodeOf(await b.Http.GetAsync("/v1/me")));
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().GetAsync("/health/live")).StatusCode);
    }

    [Fact]
    public async Task Retention_deletes_old_working_data_and_records_only_counts()
    {
        await using var factory = fixture.CreateFactory();
        var me = await new Members(factory).CreateAsync("hyderabad", 47, Gender.Woman);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var old = Notification.Create(me.Id, Notification.Types.LikeReceived, null, Notification.Targets.Request, Guid.NewGuid(), DateTimeOffset.UtcNow.AddDays(-200));
        var fresh = Notification.Create(me.Id, Notification.Types.LikeReceived, null, Notification.Targets.Request, Guid.NewGuid(), DateTimeOffset.UtcNow.AddDays(-2));
        db.Notifications.AddRange(old, fresh);
        await db.SaveChangesAsync();

        var result = await scope.ServiceProvider.GetRequiredService<DataRetentionJob>().RunAsync();

        Assert.True(result.Notifications >= 1);
        Assert.False(await db.Notifications.AnyAsync(n => n.Id == old.Id));
        Assert.True(await db.Notifications.AnyAsync(n => n.Id == fresh.Id));
        Assert.Contains(await fixture.AuditAsync("retention.run"), a => a.Entry.Detail!.StartsWith("notifications="));
    }

    [Fact]
    public async Task Detached_accounting_records_are_kept_until_the_accounting_period_ends()
    {
        await using var factory = fixture.CreateFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var plan = new SecondChapter.Domain.Billing.Plan("plus_week", 7, false, 9900);
        var expired = SecondChapter.Domain.Billing.Payment.Create(null, plan, Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow.AddYears(-9));
        expired.MarkPaid("pay_old_" + Guid.NewGuid().ToString("N")[..8], DateTimeOffset.UtcNow.AddYears(-9));
        var kept = SecondChapter.Domain.Billing.Payment.Create(null, plan, Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow.AddYears(-2));
        kept.MarkPaid("pay_kept_" + Guid.NewGuid().ToString("N")[..8], DateTimeOffset.UtcNow.AddYears(-2));
        db.Payments.AddRange(expired, kept);
        await db.SaveChangesAsync();

        var result = await scope.ServiceProvider.GetRequiredService<DataRetentionJob>().RunAsync();

        Assert.True(result.AccountingRecords >= 1);
        Assert.False(await db.Payments.AnyAsync(x => x.Id == expired.Id));
        Assert.True(await db.Payments.AnyAsync(x => x.Id == kept.Id));
    }
}
