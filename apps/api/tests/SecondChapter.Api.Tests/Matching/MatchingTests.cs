using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Profiles;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Matching;

/// <summary>M5 checkpoint: no other state for a small-city search; dormant profiles vanish; rungs need both and close on withdrawal.</summary>
[Collection(ApiCollection.Name)]
public class MatchingTests(ApiFixture fixture)
{
    // A unique community per test keeps each test's pool separate from other tests' members.
    private static string Tag() => "t" + Guid.NewGuid().ToString("N")[..10];

    private static async Task SetFilterAsync(Members.TestMember m, string city, int radius, string community, int ageMin = 25, int ageMax = 60) =>
        (await m.Http.PutAsJsonAsync("/v1/discovery/filters", new { city, radiusKm = radius, ageMin, ageMax, languages = Array.Empty<string>(), children = "any", community }))
        .EnsureSuccessStatusCode();

    private static async Task<List<Guid>> TodayAsync(Members.TestMember m) =>
        (await m.Http.GetFromJsonAsync<JsonElement>("/v1/discovery/today")).EnumerateArray().Select(c => c.GetProperty("memberId").GetGuid()).ToList();

    private static async Task<Guid> MatchAsync(Members.TestMember a, Members.TestMember b)
    {
        await a.Http.PostAsync($"/v1/discovery/{b.Id}/like", null);
        var r = await b.Http.PostAsync($"/v1/discovery/{a.Id}/like", null);
        var body = await r.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("matched", body.GetProperty("status").GetString());
        return body.GetProperty("matchId").GetGuid();
    }

    [Fact]
    public async Task A_small_city_search_never_returns_another_state_even_within_the_radius()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var tag = Tag();
        var me = await members.CreateAsync("khammam", 40, Gender.Woman, community: tag);
        var hyderabad = await members.CreateAsync("hyderabad", 42, Gender.Man, community: tag);     // TS, ~180 km
        var warangal = await members.CreateAsync("warangal", 41, Gender.Man, community: tag);       // TS, ~105 km
        var vijayawada = await members.CreateAsync("vijayawada", 43, Gender.Man, community: tag);   // AP, ~115 km: closer than Hyderabad
        await SetFilterAsync(me, "khammam", 200, tag);

        var filters = await me.Http.GetFromJsonAsync<JsonElement>("/v1/discovery/filters");
        var inRange = filters.GetProperty("citiesInRange").EnumerateArray().Select(x => x.GetString()).ToList();
        Assert.DoesNotContain("vijayawada", inRange);
        Assert.DoesNotContain("guntur", inRange);

        var today = await TodayAsync(me);
        Assert.Contains(hyderabad.Id, today);
        Assert.Contains(warangal.Id, today);
        Assert.DoesNotContain(vijayawada.Id, today);
    }

    [Fact]
    public async Task Age_band_language_children_and_the_other_persons_filters_are_all_honoured()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var tag = Tag();
        var me = await members.CreateAsync("hyderabad", 38, Gender.Woman, community: tag);
        var fits = await members.CreateAsync("hyderabad", 40, Gender.Man, community: tag);
        var tooOld = await members.CreateAsync("hyderabad", 58, Gender.Man, community: tag);
        var sameGender = await members.CreateAsync("hyderabad", 40, Gender.Woman, community: tag);
        var wantsYounger = await members.CreateAsync("hyderabad", 41, Gender.Man, community: tag);
        await SetFilterAsync(wantsYounger, "hyderabad", 50, tag, 25, 30); // I do not fit their band
        await SetFilterAsync(me, "hyderabad", 50, tag, 30, 45);

        var today = await TodayAsync(me);
        Assert.Contains(fits.Id, today);
        Assert.DoesNotContain(tooOld.Id, today);
        Assert.DoesNotContain(sameGender.Id, today);
        Assert.DoesNotContain(wantsYounger.Id, today);
    }

    [Fact]
    public async Task Dormant_profiles_vanish_automatically_from_suggestions_and_like_lists()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var tag = Tag();
        var me = await members.CreateAsync("visakhapatnam", 45, Gender.Man, community: tag);
        var her = await members.CreateAsync("visakhapatnam", 44, Gender.Woman, community: tag);
        await SetFilterAsync(me, "visakhapatnam", 50, tag);
        Assert.Contains(her.Id, await TodayAsync(me));
        (await her.Http.PostAsync($"/v1/discovery/{me.Id}/like", null)).EnsureSuccessStatusCode();

        await members.SetLastActiveAsync(her.Id, 15); // no visit for 15 days

        Assert.DoesNotContain(her.Id, await TodayAsync(me)); // same day, already computed: still re-checked
        var received = await me.Http.GetFromJsonAsync<JsonElement>("/v1/requests?direction=received");
        Assert.DoesNotContain(received.GetProperty("items").EnumerateArray(), i => i.GetProperty("other").GetProperty("memberId").GetGuid() == her.Id);
        Assert.Equal("not_available", await CodeOf(await me.Http.PostAsync($"/v1/discovery/{her.Id}/like", null)));
    }

    [Fact]
    public async Task Unverified_members_are_never_shown_and_cannot_browse()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var tag = Tag();
        var me = await members.CreateAsync("guntur", 50, Gender.Woman, community: tag);
        var unverified = await members.CreateAsync("guntur", 52, Gender.Man, verified: false, community: tag);
        await SetFilterAsync(me, "guntur", 50, tag);

        Assert.DoesNotContain(unverified.Id, await TodayAsync(me));
        Assert.Equal("verification_required", await CodeOf(await unverified.Http.GetAsync("/v1/discovery/today")));
    }

    [Fact]
    public async Task Cards_show_last_active_and_reply_rate_but_no_photos_or_hidden_fields()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var tag = Tag();
        var me = await members.CreateAsync("kakinada", 39, Gender.Man, community: tag);
        var her = await members.CreateAsync("kakinada", 37, Gender.Woman, children: 2, community: tag);
        await SetFilterAsync(me, "kakinada", 50, tag);

        var card = (await me.Http.GetFromJsonAsync<JsonElement>("/v1/discovery/today")).EnumerateArray().Single(c => c.GetProperty("memberId").GetGuid() == her.Id);
        Assert.True(card.GetProperty("verified").GetBoolean());
        Assert.NotEqual(JsonValueKind.Null, card.GetProperty("lastActiveAt").ValueKind);
        Assert.True(card.TryGetProperty("replyRatePercent", out _));
        Assert.Empty(card.GetProperty("photos").EnumerateArray());
        var fields = card.GetProperty("fields").EnumerateArray().Select(f => f.GetProperty("field").GetString()).ToList();
        Assert.Contains("children", fields);
        Assert.DoesNotContain("children_live_with", fields);
        Assert.DoesNotContain("obligations", fields);
        Assert.Equal(JsonValueKind.Null, card.GetProperty("phone").ValueKind);
    }

    [Fact]
    public async Task Like_request_statuses_go_sent_seen_accepted_and_a_mutual_like_opens_rung_one()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var a = await members.CreateAsync("rajahmundry", 41, Gender.Man);
        var b = await members.CreateAsync("rajahmundry", 39, Gender.Woman);

        Assert.Equal("sent", (await (await a.Http.PostAsync($"/v1/discovery/{b.Id}/like", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        async Task<JsonElement> Sent() => (await a.Http.GetFromJsonAsync<JsonElement>("/v1/requests?direction=sent")).GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("other").GetProperty("memberId").GetGuid() == b.Id);
        Assert.Equal("sent", (await Sent()).GetProperty("status").GetString());

        var received = (await b.Http.GetFromJsonAsync<JsonElement>("/v1/requests?direction=received")).GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("other").GetProperty("memberId").GetGuid() == a.Id);
        Assert.Equal("like", received.GetProperty("kind").GetString());
        var seen = await Sent();
        Assert.Equal("seen", seen.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, seen.GetProperty("seenAt").ValueKind);

        var accepted = await b.Http.PostAsync($"/v1/requests/{received.GetProperty("id").GetGuid()}/accept", null);
        Assert.Equal("accepted", (await Json(accepted)).GetProperty("status").GetString());
        var history = await Sent();
        Assert.Equal("accepted", history.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, history.GetProperty("respondedAt").ValueKind);

        var matches = await a.Http.GetFromJsonAsync<JsonElement>("/v1/matches");
        var match = matches.GetProperty("items").EnumerateArray().Single(m => m.GetProperty("other").GetProperty("memberId").GetGuid() == b.Id);
        Assert.Equal(1, match.GetProperty("openRung").GetInt32());
        Assert.Equal("invalid_state", await CodeOf(await b.Http.PostAsync($"/v1/requests/{received.GetProperty("id").GetGuid()}/accept", null)));
    }

    [Fact]
    public async Task A_rung_opens_only_when_both_accept_and_closes_with_everything_above_when_either_withdraws()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var a = await members.CreateAsync("srikakulam", 44, Gender.Man);
        var b = await members.CreateAsync("srikakulam", 42, Gender.Woman);
        var photoId = await AddApprovedPhotoAsync(factory, b.Id);
        var matchId = await MatchAsync(a, b);

        // Rung 1 (blurred) is open; the clear photo is not.
        Assert.Equal(HttpStatusCode.OK, (await a.Http.GetAsync($"/v1/members/{b.Id}/photos/{photoId}?variant=blurred")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Http.GetAsync($"/v1/members/{b.Id}/photos/{photoId}")).StatusCode);

        // One side alone does not open rung 2.
        var oneSide = await Json(await a.Http.PostAsync($"/v1/matches/{matchId}/reveal/2", null));
        Assert.Equal(1, oneSide.GetProperty("openRung").GetInt32());
        var bView = (await b.Http.GetFromJsonAsync<JsonElement>("/v1/matches")).GetProperty("items").EnumerateArray().Single(m => m.GetProperty("id").GetGuid() == matchId);
        Assert.Equal([2], bView.GetProperty("theyAskedFor").EnumerateArray().Select(x => x.GetInt32()));
        Assert.Equal(HttpStatusCode.NotFound, (await a.Http.GetAsync($"/v1/members/{b.Id}/photos/{photoId}")).StatusCode);

        // Rung 4 cannot jump ahead of rung 3.
        Assert.Equal("invalid_state", await CodeOf(await b.Http.PostAsync($"/v1/matches/{matchId}/reveal/4", null)));

        var both = await Json(await b.Http.PostAsync($"/v1/matches/{matchId}/reveal/2", null));
        Assert.Equal(2, both.GetProperty("openRung").GetInt32());
        Assert.Equal(HttpStatusCode.OK, (await a.Http.GetAsync($"/v1/members/{b.Id}/photos/{photoId}")).StatusCode);

        // Rung 3 via a number request, then rung 4.
        await a.Http.PostAsync($"/v1/matches/{matchId}/reveal/3", null);
        var numberRequest = (await b.Http.GetFromJsonAsync<JsonElement>("/v1/requests?direction=received")).GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("kind").GetString() == "number_request" && i.GetProperty("matchId").GetGuid() == matchId);
        (await b.Http.PostAsync($"/v1/requests/{numberRequest.GetProperty("id").GetGuid()}/accept", null)).EnsureSuccessStatusCode();
        var atThree = await a.Http.GetFromJsonAsync<JsonElement>($"/v1/matches/{matchId}");
        Assert.Equal(3, atThree.GetProperty("openRung").GetInt32());
        Assert.StartsWith("+91", atThree.GetProperty("other").GetProperty("phone").GetString());
        Assert.Equal("Family", atThree.GetProperty("other").GetProperty("familyName").GetString());
        await a.Http.PostAsync($"/v1/matches/{matchId}/reveal/4", null);
        var full = await Json(await b.Http.PostAsync($"/v1/matches/{matchId}/reveal/4", null));
        Assert.Equal(4, full.GetProperty("openRung").GetInt32());
        Assert.Contains(full.GetProperty("other").GetProperty("fields").EnumerateArray(), f => f.GetProperty("field").GetString() == "obligations");

        // B withdraws rung 2: rungs 2, 3 and 4 close for both; the phone and the clear photo disappear.
        var withdrawn = await Json(await b.Http.DeleteAsync($"/v1/matches/{matchId}/reveal/2"));
        Assert.Equal(1, withdrawn.GetProperty("openRung").GetInt32());
        var aNow = await a.Http.GetFromJsonAsync<JsonElement>($"/v1/matches/{matchId}");
        Assert.Equal(1, aNow.GetProperty("openRung").GetInt32());
        Assert.Equal(JsonValueKind.Null, aNow.GetProperty("other").GetProperty("phone").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Http.GetAsync($"/v1/members/{b.Id}/photos/{photoId}")).StatusCode);
        Assert.All(aNow.GetProperty("ladder").EnumerateArray().Where(r => r.GetProperty("rung").GetInt32() >= 2), r => Assert.False(r.GetProperty("open").GetBoolean()));
    }

    [Fact]
    public async Task Pass_hides_and_politely_declines_their_like()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var tag = Tag();
        var me = await members.CreateAsync("vizianagaram", 47, Gender.Woman, community: tag);
        var him = await members.CreateAsync("vizianagaram", 49, Gender.Man, community: tag);
        await SetFilterAsync(me, "vizianagaram", 50, tag);
        await him.Http.PostAsync($"/v1/discovery/{me.Id}/like", null);

        Assert.Equal(HttpStatusCode.NoContent, (await me.Http.PostAsync($"/v1/discovery/{him.Id}/pass", null)).StatusCode);

        Assert.DoesNotContain(him.Id, await TodayAsync(me));
        var his = (await him.Http.GetFromJsonAsync<JsonElement>("/v1/requests?direction=sent")).GetProperty("items")[0];
        Assert.Equal("declined", his.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Block_hides_everywhere_and_closes_the_match()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var a = await members.CreateAsync("anakapalle", 44, Gender.Man);
        var b = await members.CreateAsync("anakapalle", 42, Gender.Woman);
        var matchId = await MatchAsync(a, b);

        Assert.Equal(HttpStatusCode.NoContent, (await b.Http.PostAsync($"/v1/members/{a.Id}/block", null)).StatusCode);

        Assert.DoesNotContain((await a.Http.GetFromJsonAsync<JsonElement>("/v1/matches")).GetProperty("items").EnumerateArray(), m => m.GetProperty("id").GetGuid() == matchId);
        Assert.Equal("not_available", await CodeOf(await a.Http.PostAsync($"/v1/discovery/{b.Id}/like", null)));
        Assert.Contains(await fixture.AuditAsync("member.blocked"), x => x.Entry.Actor == $"member:{b.Id}");
    }

    [Fact]
    public async Task Open_requests_expire()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var a = await members.CreateAsync("nizamabad", 33, Gender.Man);
        var b = await members.CreateAsync("nizamabad", 31, Gender.Woman);
        await a.Http.PostAsync($"/v1/discovery/{b.Id}/like", null);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Requests.Where(r => r.FromMemberId == a.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1)));

        await scope.ServiceProvider.GetRequiredService<RequestExpiryJob>().RunAsync();

        var sent = (await a.Http.GetFromJsonAsync<JsonElement>("/v1/requests?direction=sent")).GetProperty("items")[0];
        Assert.Equal("expired", sent.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("mumbai", 50, 25, 40)]
    [InlineData("hyderabad", 75, 25, 40)]
    [InlineData("hyderabad", 50, 40, 25)]
    [InlineData("hyderabad", 50, 16, 40)]
    public async Task Filters_are_validated(string city, int radius, int min, int max)
    {
        await using var factory = fixture.CreateFactory();
        var me = await new Members(factory).CreateAsync("hyderabad", 40, Gender.Woman);
        Assert.Equal("validation_failed", await CodeOf(await me.Http.PutAsJsonAsync("/v1/discovery/filters",
            new { city, radiusKm = radius, ageMin = min, ageMax = max, children = "any" })));
    }

    private static async Task<Guid> AddApprovedPhotoAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory, Guid memberId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
        var photo = Photo.Create(memberId, 0, DateTimeOffset.UtcNow);
        await store.PutAsync(photo.ClearKey, [0xFF, 0xD8, 0xFF, 1], "image/jpeg");
        await store.PutAsync(photo.BlurredKey, [0xFF, 0xD8, 0xFF, 2], "image/jpeg");
        photo.Decide(Guid.NewGuid(), true, null, DateTimeOffset.UtcNow);
        db.Photos.Add(photo);
        await db.SaveChangesAsync();
        return photo.Id;
    }
}
