using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Api.Tests.Matching;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Members;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Messaging;

/// <summary>M6 checkpoint: real-time chat with no paywall; UPI blocked in early chat; notifications open their item;
/// a report gets an outcome the reporter sees; an unanswered ticket escalates.</summary>
[Collection(ApiCollection.Name)]
public class ChatSafetySupportTests(ApiFixture fixture)
{
    private static async Task<(Members.TestMember A, Members.TestMember B, Guid MatchId)> MatchedPairAsync(Members members)
    {
        var a = await members.CreateAsync("hyderabad", 45, Gender.Man);
        var b = await members.CreateAsync("hyderabad", 43, Gender.Woman);
        await a.Http.PostAsync($"/v1/discovery/{b.Id}/like", null);
        var r = await (await b.Http.PostAsync($"/v1/discovery/{a.Id}/like", null)).Content.ReadFromJsonAsync<JsonElement>();
        return (a, b, r.GetProperty("matchId").GetGuid());
    }

    private static Task<HttpResponseMessage> SendAsync(Members.TestMember m, Guid matchId, string text, string? key = null) =>
        m.Http.PostAsJsonAsync($"/v1/matches/{matchId}/messages", new { text, clientKey = key ?? Guid.NewGuid().ToString("N") });

    private static HubConnection Hub(WebApplicationFactory<Program> factory, Members.TestMember m) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "/v1/hubs/chat"), o =>
            {
                o.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                o.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
                o.AccessTokenProvider = () => Task.FromResult<string?>(m.Http.DefaultRequestHeaders.Authorization!.Parameter);
            })
            .Build();

    [Fact]
    public async Task Two_matches_chat_in_real_time_with_no_paywall_and_see_seen_receipts()
    {
        await using var factory = fixture.CreateFactory();
        var (a, b, matchId) = await MatchedPairAsync(new Members(factory));
        await using var hubB = Hub(factory, b);
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        hubB.On<JsonElement>("message", m => received.TrySetResult(m));
        await hubB.StartAsync();

        var sent = await SendAsync(a, matchId, "Namaste! How was your day?");
        Assert.Equal(HttpStatusCode.OK, sent.StatusCode); // no plan, no payment: chat is always free

        var pushed = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("Namaste! How was your day?", pushed.GetProperty("message").GetProperty("text").GetString());

        var bList = await b.Http.GetFromJsonAsync<JsonElement>($"/v1/matches/{matchId}/messages");
        Assert.Equal("sent", bList[0].GetProperty("status").GetString());
        (await b.Http.PostAsync($"/v1/matches/{matchId}/messages/seen", null)).EnsureSuccessStatusCode();
        var aList = await a.Http.GetFromJsonAsync<JsonElement>($"/v1/matches/{matchId}/messages");
        Assert.Equal("seen", aList[0].GetProperty("status").GetString());
        Assert.True(aList[0].GetProperty("mine").GetBoolean());
    }

    [Fact]
    public async Task Sends_are_idempotent_and_bodies_are_encrypted_at_rest()
    {
        await using var factory = fixture.CreateFactory();
        var (a, _, matchId) = await MatchedPairAsync(new Members(factory));
        var marker = "SECRET-CHAT-" + Guid.NewGuid().ToString("N");

        var first = await Json(await SendAsync(a, matchId, marker, "same-key-1"));
        var retry = await Json(await SendAsync(a, matchId, marker, "same-key-1"));
        Assert.Equal(first.GetProperty("id").GetGuid(), retry.GetProperty("id").GetGuid());

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = await db.Messages.Where(m => m.MatchId == matchId).ToListAsync();
        Assert.Single(stored);
        Assert.DoesNotContain(marker, Encoding.UTF8.GetString(stored[0].Body));
        Assert.DoesNotContain(marker, fixture.Logs.All);
    }

    [Fact]
    public async Task A_upi_id_in_early_chat_is_blocked_with_a_reason_and_never_stored()
    {
        await using var factory = fixture.CreateFactory();
        var (a, b, matchId) = await MatchedPairAsync(new Members(factory));

        var blocked = await SendAsync(a, matchId, "Please send 2000 to ravi@okaxis for my mother's medicine");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        var body = await Json(blocked);
        Assert.Equal("message_blocked", body.GetProperty("code").GetString());
        Assert.Equal("money_request", body.GetProperty("reason").GetString());

        Assert.Equal("off_platform_contact", (await Json(await SendAsync(a, matchId, "add me on telegram"))).GetProperty("reason").GetString());
        Assert.Empty((await b.Http.GetFromJsonAsync<JsonElement>($"/v1/matches/{matchId}/messages")).EnumerateArray());
        Assert.Contains(await fixture.AuditAsync("chat.blocked"), x => x.Entry.Target == $"match:{matchId}" && x.Entry.Detail == "reason=money_request");
    }

    [Fact]
    public async Task Investment_talk_is_delivered_with_a_warning_and_queued_for_review()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0);
        var (a, b, matchId) = await MatchedPairAsync(new Members(factory));

        (await SendAsync(a, matchId, "I can show you a crypto investment with guaranteed returns")).EnsureSuccessStatusCode();

        var seenByB = (await b.Http.GetFromJsonAsync<JsonElement>($"/v1/matches/{matchId}/messages"))[0];
        Assert.Equal("be_careful", seenByB.GetProperty("warning").GetString());
        var support = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Support));
        var queue = await support.GetFromJsonAsync<JsonElement>("/admin/v1/reports");
        var auto = queue.EnumerateArray().Single(r => r.GetProperty("targetMemberId").GetGuid() == a.Id);
        Assert.True(auto.GetProperty("automatic").GetBoolean());
        Assert.Equal("auto_investment", auto.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task Every_notification_opens_its_item_and_dormant_actors_send_none()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var (a, b, matchId) = await MatchedPairAsync(members);
        await SendAsync(a, matchId, "Hello");
        await a.Http.PostAsync($"/v1/matches/{matchId}/reveal/2", null);

        var notes = (await b.Http.GetFromJsonAsync<JsonElement>("/v1/notifications")).GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(notes, n => n.GetProperty("type").GetString() == "like_received");
        Assert.Contains(notes, n => n.GetProperty("type").GetString() == "match_created");
        Assert.Contains(notes, n => n.GetProperty("type").GetString() == "message_received");
        Assert.Contains(notes, n => n.GetProperty("type").GetString() == "reveal_requested");
        foreach (var n in notes)
        {
            var target = n.GetProperty("targetId").GetGuid();
            var opens = n.GetProperty("targetType").GetString() switch
            {
                "match" => (await b.Http.GetAsync($"/v1/matches/{target}")).StatusCode == HttpStatusCode.OK,
                "request" => (await b.Http.GetFromJsonAsync<JsonElement>("/v1/requests?direction=received")).GetProperty("items").EnumerateArray()
                    .Any(i => i.GetProperty("id").GetGuid() == target),
                _ => false,
            };
            Assert.True(opens, $"{n.GetProperty("type")} does not open its item");
        }

        // A dormant member's actions notify nobody.
        var lonely = await members.CreateAsync("hyderabad", 44, Gender.Woman);
        var before = (await lonely.Http.GetFromJsonAsync<JsonElement>("/v1/notifications/unread-count")).GetProperty("count").GetInt32();
        await a.Http.PostAsync($"/v1/discovery/{lonely.Id}/like", null); // a is active: this notifies
        // Any call by a would mark a active again, so make a dormant in the database and raise an event for a directly.
        await members.SetLastActiveAsync(a.Id, 20);
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SecondChapter.Api.Features.Messaging.NotificationService>()
            .NotifyAsync(lonely.Id, "like_received", a.Id, "request", Guid.NewGuid(), CancellationToken.None);
        var after = (await lonely.Http.GetFromJsonAsync<JsonElement>("/v1/notifications/unread-count")).GetProperty("count").GetInt32();
        Assert.Equal(before + 1, after); // the like while active counted; the one from the dormant actor did not
    }

    [Fact]
    public async Task A_report_gets_an_outcome_the_reporter_sees_within_24_hours()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0);
        var (a, b, matchId) = await MatchedPairAsync(new Members(factory));

        var report = await Json(await b.Http.PostAsJsonAsync("/v1/reports", new { memberId = a.Id, reason = "scam_or_money", note = "Asked for money", matchId, alsoBlock = true }));
        Assert.Equal("open", report.GetProperty("status").GetString());
        Assert.True(report.GetProperty("dueAt").GetDateTimeOffset() <= DateTimeOffset.UtcNow.AddHours(24.1));
        Assert.Equal("invalid_state", await CodeOf(await SendAsync(a, matchId, "hello?"))); // blocked: the match ended

        var support = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Support), "203.0.113.70");
        var id = report.GetProperty("id").GetGuid();
        (await support.PostAsJsonAsync($"/admin/v1/reports/{id}/resolve", new { outcome = "suspended", note = "Confirmed scam pattern." })).EnsureSuccessStatusCode();

        var mine = (await b.Http.GetFromJsonAsync<JsonElement>("/v1/reports")).EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == id);
        Assert.Equal("resolved", mine.GetProperty("status").GetString());
        Assert.Equal("suspended", mine.GetProperty("outcome").GetString());
        var outcomeNote = (await b.Http.GetFromJsonAsync<JsonElement>("/v1/notifications")).GetProperty("items").EnumerateArray()
            .Single(n => n.GetProperty("type").GetString() == "report_outcome");
        Assert.Equal(id, outcomeNote.GetProperty("targetId").GetGuid());
        Assert.Equal("account_inactive", await CodeOf(await a.Http.GetAsync("/v1/me"))); // suspended
        Assert.Contains(await fixture.AuditAsync("report.resolved"), x => x.Entry.Detail == "outcome=suspended" && x.Ip == "203.0.113.70");
    }

    [Fact]
    public async Task The_reporter_sees_who_they_reported_and_no_one_else_gets_the_report()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var reporter = await members.CreateAsync("hyderabad", 45, Gender.Woman);
        var reported = await members.CreateAsync("hyderabad", 47, Gender.Man);
        var sent = await Json(await reporter.Http.PostAsJsonAsync("/v1/reports", new { memberId = reported.Id, reason = "harassment" }));
        Assert.Equal(reported.Name, sent.GetProperty("reportedFirstName").GetString());

        var mine = (await reporter.Http.GetFromJsonAsync<JsonElement>("/v1/reports")).EnumerateArray().Single();
        Assert.Equal(reported.Name, mine.GetProperty("reportedFirstName").GetString());

        // Only the reporter's own list carries reports, and so the name: the reported member sees nothing.
        Assert.Empty((await reported.Http.GetFromJsonAsync<JsonElement>("/v1/reports")).EnumerateArray());
    }

    [Fact]
    public async Task Once_the_reported_member_asks_to_delete_their_account_the_name_is_null()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);
        var reporter = await members.CreateAsync("hyderabad", 45, Gender.Woman);
        var reported = await members.CreateAsync("hyderabad", 47, Gender.Man);
        (await reporter.Http.PostAsJsonAsync("/v1/reports", new { memberId = reported.Id, reason = "fake_profile" })).EnsureSuccessStatusCode();
        (await reported.Http.DeleteAsync("/v1/me")).EnsureSuccessStatusCode();

        var mine = (await reporter.Http.GetFromJsonAsync<JsonElement>("/v1/reports")).EnumerateArray().Single();
        Assert.Equal(JsonValueKind.Null, mine.GetProperty("reportedFirstName").ValueKind);
        Assert.Equal("fake_profile", mine.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task An_unanswered_ticket_escalates_to_the_named_owner_and_a_reply_notifies_the_member()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0);
        var m = await new Members(factory).CreateAsync("hyderabad", 50, Gender.Woman);

        var ticket = await Json(await m.Http.PostAsJsonAsync("/v1/support/tickets", new { category = "verification", message = "My document upload keeps failing." }));
        Assert.StartsWith("SC-", ticket.GetProperty("number").GetString());
        Assert.Equal(24, ticket.GetProperty("responseHours").GetInt32());
        var id = ticket.GetProperty("id").GetGuid();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.SupportTickets.Where(t => t.Id == id).ExecuteUpdateAsync(s => s.SetProperty(t => t.ResponseDueAt, DateTimeOffset.UtcNow.AddMinutes(-1)));
            Assert.True(await scope.ServiceProvider.GetRequiredService<SupportEscalationJob>().RunAsync() >= 1);
        }

        var support = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Support));
        var escalated = await support.GetFromJsonAsync<JsonElement>("/admin/v1/support/tickets?status=escalated");
        var item = escalated.EnumerateArray().Single(t => t.GetProperty("id").GetGuid() == id);
        Assert.Equal(ApiFixture.EscalationOwner, item.GetProperty("escalatedTo").GetGuid());

        (await support.PostAsJsonAsync($"/admin/v1/support/tickets/{id}/reply", new { message = "Sorry for the wait. Please try again now." })).EnsureSuccessStatusCode();
        var mine = await m.Http.GetFromJsonAsync<JsonElement>($"/v1/support/tickets/{id}");
        Assert.Equal("answered", mine.GetProperty("status").GetString());
        Assert.Equal(2, mine.GetProperty("messages").GetArrayLength());
        Assert.Contains((await m.Http.GetFromJsonAsync<JsonElement>("/v1/notifications")).GetProperty("items").EnumerateArray(),
            n => n.GetProperty("type").GetString() == "support_reply" && n.GetProperty("targetId").GetGuid() == id);
    }

    [Fact]
    public async Task After_name_and_phone_are_shared_money_talk_is_flagged_not_blocked()
    {
        await using var factory = fixture.CreateFactory();
        var (a, b, matchId) = await MatchedPairAsync(new Members(factory));
        foreach (var rung in new[] { 2, 3 })
        {
            await a.Http.PostAsync($"/v1/matches/{matchId}/reveal/{rung}", null);
            await b.Http.PostAsync($"/v1/matches/{matchId}/reveal/{rung}", null);
        }

        var r = await SendAsync(a, matchId, "Can you send money 5000 please");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("be_careful", (await b.Http.GetFromJsonAsync<JsonElement>($"/v1/matches/{matchId}/messages"))[0].GetProperty("warning").GetString());
    }
}
