using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Domain.Members;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Matching;

/// <summary>
/// UI checkpoint 1, decision 3: the filter sheet's live count. A number only, nothing saved, the same rules as
/// the real suggestions, and rate-limited per member.
/// </summary>
[Collection(ApiCollection.Name)]
public class FilterPreviewTests(ApiFixture fixture)
{
    private static string Tag() => "t" + Guid.NewGuid().ToString("N")[..10];

    private static object Filter(string tag, int ageMin, int ageMax, string city = "hyderabad", int radiusKm = 50) =>
        new { city, radiusKm, ageMin, ageMax, languages = Array.Empty<string>(), children = "any", community = tag };

    private static Task<HttpResponseMessage> PreviewAsync(Members.TestMember m, object filter) =>
        m.Http.PostAsJsonAsync("/v1/discovery/filters/preview", filter);

    [Fact]
    public async Task The_count_matches_what_saving_would_show_and_nothing_is_saved()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var tag = Tag();
        var me = await members.CreateAsync("hyderabad", 40, Gender.Woman, community: tag);
        await members.CreateAsync("hyderabad", 40, Gender.Man, community: tag);
        await members.CreateAsync("hyderabad", 45, Gender.Man, community: tag);
        await members.CreateAsync("hyderabad", 58, Gender.Man, community: tag);
        await members.CreateAsync("visakhapatnam", 44, Gender.Man, community: tag); // another state
        (await me.Http.PutAsJsonAsync("/v1/discovery/filters", Filter(tag, 30, 60))).EnsureSuccessStatusCode();
        var before = await me.Http.GetFromJsonAsync<JsonElement>("/v1/discovery/today");
        Assert.Equal(3, before.GetArrayLength());

        var response = await PreviewAsync(me, Filter(tag, 30, 50));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, body.GetProperty("count").GetInt32());
        Assert.Single(body.EnumerateObject()); // a number only: no ids, names or cards

        // Nothing saved: the filters and today's suggestions are as they were.
        var saved = await me.Http.GetFromJsonAsync<JsonElement>("/v1/discovery/filters");
        Assert.Equal(60, saved.GetProperty("ageMax").GetInt32());
        Assert.Equal(3, (await me.Http.GetFromJsonAsync<JsonElement>("/v1/discovery/today")).GetArrayLength());

        // Saving the same filters gives the number the preview promised.
        (await me.Http.PutAsJsonAsync("/v1/discovery/filters", Filter(tag, 30, 50))).EnsureSuccessStatusCode();
        Assert.Equal(2, (await me.Http.GetFromJsonAsync<JsonElement>("/v1/discovery/today")).GetArrayLength());
    }

    [Fact]
    public async Task Without_the_badge_there_is_no_count()
    {
        await using var factory = fixture.CreateFactory();
        var me = await new Members(factory).CreateAsync("hyderabad", 40, Gender.Woman, verified: false);
        Assert.Equal("verification_required", await CodeOf(await PreviewAsync(me, Filter(Tag(), 30, 50))));
    }

    [Fact]
    public async Task Invalid_filters_are_refused_like_on_save()
    {
        await using var factory = fixture.CreateFactory();
        var me = await new Members(factory).CreateAsync("hyderabad", 40, Gender.Woman);
        Assert.Equal("validation_failed", await CodeOf(await PreviewAsync(me, Filter(Tag(), 50, 30))));
        Assert.Equal("validation_failed", await CodeOf(await PreviewAsync(me, Filter(Tag(), 30, 50, city: "mumbai"))));
    }

    [Fact]
    public async Task The_count_is_rate_limited_per_member()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string>
        {
            ["RateLimits:member-filter-preview"] = "2",
        });
        var members = new Members(factory);
        var me = await members.CreateAsync("hyderabad", 40, Gender.Woman);
        var other = await members.CreateAsync("hyderabad", 41, Gender.Woman);
        var tag = Tag();

        Assert.Equal(HttpStatusCode.OK, (await PreviewAsync(me, Filter(tag, 30, 50))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PreviewAsync(me, Filter(tag, 30, 51))).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await PreviewAsync(me, Filter(tag, 30, 52))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PreviewAsync(other, Filter(tag, 30, 50))).StatusCode); // per member
    }
}
