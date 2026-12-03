using System.Net;
using SecondChapter.Application.Staff;

namespace SecondChapter.Admin.Tests;

[Collection(AdminCollection.Name)]
public class OperationsPagesTests(AdminFixture fx)
{
    private void Arrange()
    {
        fx.Api.Json("GET admin/v1/ops/funnel", new
        {
            from = "2026-11-04", to = "2026-12-03",
            steps = new object[]
            {
                new { @event = "waitlist_joined", count = 40, percentOfPrevious = (int?)null },
                new { @event = "signed_up", count = 10, percentOfPrevious = (int?)null },
                new { @event = "verified", count = 8, percentOfPrevious = (int?)80 },
                new { @event = "first_payment", count = 3, percentOfPrevious = (int?)38 },
            },
        });
        fx.Api.Json("GET admin/v1/ops/health-reports", new
        {
            items = new[] { new { day = "2026-12-03", createdAt = DateTimeOffset.UtcNow, report = new { members_total = 12, reports_overdue = 0, funnel = new { signed_up = 2 } } } },
            page = 1, pageSize = 14, total = 1,
        });
        fx.Api.Json("POST admin/v1/ops/test-alert", new { sent = true });
        fx.Api.Json("POST admin/v1/ops/health-reports/run", new { day = "2026-12-03" });
        fx.Api.Json("GET admin/v1/ops/feedback", new
        {
            items = new object[]
            {
                new { id = Guid.NewGuid(), rating = 2, text = "Too few matches in Vizag.", context = "general", memberId = (Guid?)null, createdAt = DateTimeOffset.UtcNow },
                new { id = Guid.NewGuid(), rating = 5, text = "Felt safe.", context = "after_first_match", memberId = (Guid?)Guid.Parse("11111111-2222-3333-4444-555555555555"), createdAt = DateTimeOffset.UtcNow },
            },
            page = 1, pageSize = 50, total = 2,
        });
    }

    [Fact]
    public async Task Admin_sees_funnel_and_health_report_and_can_send_a_test_alert()
    {
        Arrange();
        var (client, staff) = await fx.SignedInAsync(StaffRoles.Admin);
        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/operations")).Content.ReadAsStringAsync());
        Assert.Contains("First payment", html);
        Assert.Contains("38%", html);
        Assert.Contains("members_total", html);
        Assert.Contains("funnel.signed_up", html);
        Assert.Contains("data-testid=\"test-alert\"", html);

        var post = await AdminFixture.PostBlazorFormAsync(client, "/operations", "test-alert", new());
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var sent = fx.Api.Requests.Last(r => r.Path == "admin/v1/ops/test-alert");
        Assert.Equal(staff.Id.ToString(), sent.StaffId);

        post = await AdminFixture.PostBlazorFormAsync(client, "/operations", "run-report", new());
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Contains(fx.Api.Requests, r => r.Path == "admin/v1/ops/health-reports/run");
    }

    [Fact]
    public async Task A_refused_alert_shows_what_to_check()
    {
        Arrange();
        fx.Api.Json("POST admin/v1/ops/test-alert", new { code = "alert_failed" }, HttpStatusCode.BadGateway);
        var (client, _) = await fx.SignedInAsync(StaffRoles.Admin);
        var post = await AdminFixture.PostBlazorFormAsync(client, "/operations", "test-alert", new());
        Assert.Contains("Alerts__WebhookUrl", await post.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Support_sees_the_numbers_but_cannot_send_alerts()
    {
        Arrange();
        var (client, _) = await fx.SignedInAsync(StaffRoles.Support);
        var html = await (await client.GetAsync("/operations")).Content.ReadAsStringAsync();
        Assert.Contains("Funnel", html);
        Assert.DoesNotContain("data-testid=\"test-alert\"", html);
        Assert.DoesNotContain("data-testid=\"run-report\"", html);
    }

    [Fact]
    public async Task Feedback_is_anonymous_unless_the_member_asked_for_contact()
    {
        Arrange();
        var (client, _) = await fx.SignedInAsync(StaffRoles.Support);
        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/feedback")).Content.ReadAsStringAsync());
        Assert.Contains("Too few matches in Vizag.", html);
        Assert.Contains("Anonymous", html);
        Assert.Contains("member 11111111-2222-3333-4444-555555555555", html);
    }

    [Fact]
    public async Task Reviewers_cannot_open_operations_or_feedback()
    {
        Arrange();
        var (client, _) = await fx.SignedInAsync(StaffRoles.Reviewer);
        foreach (var page in new[] { "/operations", "/feedback" })
        {
            var res = await client.GetAsync(page);
            Assert.True(res.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Forbidden);
        }
    }
}
