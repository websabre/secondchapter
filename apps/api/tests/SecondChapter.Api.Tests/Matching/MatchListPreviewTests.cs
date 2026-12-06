using System.Net.Http.Json;
using System.Text.Json;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Domain.Members;

namespace SecondChapter.Api.Tests.Matching;

/// <summary>
/// UI checkpoint 1, decision 3: the Chats list shows each match's newest message and how many are unread. Only the
/// two members see them; the text is cut short; reading the chat clears the count.
/// </summary>
[Collection(ApiCollection.Name)]
public class MatchListPreviewTests(ApiFixture fixture)
{
    private static async Task<(Members.TestMember A, Members.TestMember B, Guid MatchId)> MatchedPairAsync(Members members)
    {
        var a = await members.CreateAsync("hyderabad", 45, Gender.Man);
        var b = await members.CreateAsync("hyderabad", 43, Gender.Woman);
        await a.Http.PostAsync($"/v1/discovery/{b.Id}/like", null);
        var r = await (await b.Http.PostAsync($"/v1/discovery/{a.Id}/like", null)).Content.ReadFromJsonAsync<JsonElement>();
        return (a, b, r.GetProperty("matchId").GetGuid());
    }

    private static async Task SendAsync(Members.TestMember m, Guid matchId, string text) =>
        (await m.Http.PostAsJsonAsync($"/v1/matches/{matchId}/messages", new { text, clientKey = Guid.NewGuid().ToString("N") })).EnsureSuccessStatusCode();

    private static async Task<JsonElement> ItemAsync(Members.TestMember m, Guid matchId) =>
        (await m.Http.GetFromJsonAsync<JsonElement>("/v1/matches")).GetProperty("items").EnumerateArray()
        .Single(i => i.GetProperty("id").GetGuid() == matchId);

    [Fact]
    public async Task A_new_match_has_no_last_message_and_nothing_unread()
    {
        await using var factory = fixture.CreateFactory();
        var (a, _, matchId) = await MatchedPairAsync(new Members(factory));
        var item = await ItemAsync(a, matchId);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("lastMessage").ValueKind);
        Assert.Equal(0, item.GetProperty("unread").GetInt32());
    }

    [Fact]
    public async Task Each_side_sees_the_newest_message_and_only_their_own_unread_count_which_reading_clears()
    {
        await using var factory = fixture.CreateFactory();
        var (a, b, matchId) = await MatchedPairAsync(new Members(factory));
        await SendAsync(a, matchId, "Hello, how are you?");
        await SendAsync(a, matchId, "I liked your line about music.");

        var forB = await ItemAsync(b, matchId);
        Assert.Equal("I liked your line about music.", forB.GetProperty("lastMessage").GetProperty("text").GetString());
        Assert.False(forB.GetProperty("lastMessage").GetProperty("mine").GetBoolean());
        Assert.Equal(2, forB.GetProperty("unread").GetInt32());

        var forA = await ItemAsync(a, matchId);
        Assert.True(forA.GetProperty("lastMessage").GetProperty("mine").GetBoolean());
        Assert.Equal(0, forA.GetProperty("unread").GetInt32()); // your own messages are never unread for you

        (await b.Http.PostAsync($"/v1/matches/{matchId}/messages/seen", null)).EnsureSuccessStatusCode();
        Assert.Equal(0, (await ItemAsync(b, matchId)).GetProperty("unread").GetInt32());
    }

    [Fact]
    public async Task The_list_puts_the_most_recent_activity_first()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var me = await members.CreateAsync("hyderabad", 45, Gender.Man);
        async Task<Guid> MatchWithAsync()
        {
            var other = await members.CreateAsync("hyderabad", 43, Gender.Woman);
            await me.Http.PostAsync($"/v1/discovery/{other.Id}/like", null);
            var r = await (await other.Http.PostAsync($"/v1/discovery/{me.Id}/like", null)).Content.ReadFromJsonAsync<JsonElement>();
            return r.GetProperty("matchId").GetGuid();
        }

        async Task<List<Guid>> OrderAsync() =>
            (await me.Http.GetFromJsonAsync<JsonElement>("/v1/matches")).GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("id").GetGuid()).ToList();

        var older = await MatchWithAsync();
        var newer = await MatchWithAsync();
        Assert.Equal([newer, older], await OrderAsync()); // no messages: newest match first

        await SendAsync(me, older, "Hello again");
        Assert.Equal([older, newer], await OrderAsync()); // a fresh message rises above a quiet newer match

        await SendAsync(me, newer, "Namaste");
        Assert.Equal([newer, older], await OrderAsync());
    }

    [Fact]
    public async Task A_long_message_is_cut_short_in_the_list()
    {
        await using var factory = fixture.CreateFactory();
        var (a, b, matchId) = await MatchedPairAsync(new Members(factory));
        await SendAsync(a, matchId, new string('a', 300));
        var text = (await ItemAsync(b, matchId)).GetProperty("lastMessage").GetProperty("text").GetString()!;
        Assert.Equal(120, text.Length);
        Assert.EndsWith("…", text);
    }

    [Fact]
    public async Task Someone_outside_the_match_never_sees_its_messages()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var (a, _, matchId) = await MatchedPairAsync(members);
        await SendAsync(a, matchId, "Private words.");
        var outsider = await members.CreateAsync("hyderabad", 44, Gender.Woman);
        var list = await outsider.Http.GetStringAsync("/v1/matches");
        Assert.DoesNotContain(matchId.ToString(), list);
        Assert.DoesNotContain("Private words.", list);
    }
}
