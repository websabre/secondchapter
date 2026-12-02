using System.Net;
using System.Text.Json;
using SecondChapter.Application.Staff;

namespace SecondChapter.Admin.Tests;

[Collection(AdminCollection.Name)]
public class ReportsSupportPagesTests(AdminFixture fx)
{
    [Fact]
    public async Task Reports_show_overdue_and_flagged_text_and_the_outcome_is_sent()
    {
        var id = Guid.NewGuid();
        fx.Api.Json("GET admin/v1/reports", new[]
        {
            new { id, reporterId = (Guid?)null, targetMemberId = Guid.NewGuid(), targetName = "Kiran", reason = "auto_investment", note = (string?)null,
                  automatic = true, status = "open", outcome = (string?)null, createdAt = DateTimeOffset.UtcNow.AddHours(-30),
                  dueAt = DateTimeOffset.UtcNow.AddHours(-6), overdue = true, flaggedMessage = "crypto with guaranteed returns" },
        });
        fx.Api.Json($"POST admin/v1/reports/{id}/resolve", new { status = "resolved" });
        var (client, user) = await fx.SignedInAsync(StaffRoles.Support);

        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/reports")).Content.ReadAsStringAsync());
        Assert.Contains("OVERDUE", html);
        Assert.Contains("crypto with guaranteed returns", html);
        Assert.Contains("Automatic flag: investment talk", html);

        var post = await AdminFixture.PostBlazorFormAsync(client, "/reports", $"resolve-{id}", new() { ["ReportId"] = id.ToString(), ["Outcome"] = "warned" });
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        using var body = JsonDocument.Parse(fx.Api.Requests.Last(r => r.Path == $"admin/v1/reports/{id}/resolve").Body!);
        Assert.Equal("warned", body.RootElement.GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task Support_ticket_thread_and_reply()
    {
        var id = Guid.NewGuid();
        var ticket = new
        {
            id, number = "SC-001042", category = "verification", status = "open", createdAt = DateTimeOffset.UtcNow, responseDueAt = DateTimeOffset.UtcNow,
            responseHours = 24, escalated = true, escalatedTo = Guid.NewGuid(),
            messages = new[] { new { fromStaff = false, body = "Upload keeps failing", at = DateTimeOffset.UtcNow } },
        };
        fx.Api.Json("GET admin/v1/support/tickets", new[] { ticket });
        fx.Api.Json($"GET admin/v1/support/tickets/{id}", ticket);
        fx.Api.Json($"POST admin/v1/support/tickets/{id}/reply", ticket);
        var (client, _) = await fx.SignedInAsync(StaffRoles.Support);

        Assert.Contains("SC-001042", await (await client.GetAsync("/support?view=escalated")).Content.ReadAsStringAsync());
        Assert.Contains("Upload keeps failing", await (await client.GetAsync($"/support/{id}")).Content.ReadAsStringAsync());
        var post = await AdminFixture.PostBlazorFormAsync(client, $"/support/{id}", "reply", new() { ["Message"] = "Please try again now." });
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Contains(fx.Api.Requests, r => r.Path == $"admin/v1/support/tickets/{id}/reply" && r.Body!.Contains("Please try again now."));
    }

    [Fact]
    public async Task Reviewers_cannot_open_reports_or_support()
    {
        var (client, _) = await fx.SignedInAsync(StaffRoles.Reviewer);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/reports")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/support")).StatusCode);
    }
}
