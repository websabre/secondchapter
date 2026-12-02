using System.Net;
using System.Text;
using SecondChapter.Application.Staff;

namespace SecondChapter.Admin.Tests;

[Collection(AdminCollection.Name)]
public class WaitlistPageTests(AdminFixture fx)
{
    private void GivenWaitlist() => fx.Api.Json("GET admin/v1/waitlist", new
    {
        items = new[]
        {
            new { id = Guid.NewGuid(), name = "Lakshmi Devi", phone = "+91 98765 43210", city = "Hyderabad", language = "te",
                  consentVersion = 1, consentText = "నేను అంగీకరిస్తున్నాను", createdAt = DateTimeOffset.UtcNow },
        },
        page = 1, pageSize = 50, total = 1,
    });

    [Fact]
    public async Task Support_sees_the_waitlist_and_the_api_learns_who_asked_and_from_where()
    {
        GivenWaitlist();
        var (client, user) = await fx.SignedInAsync(StaffRoles.Support);
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.61");

        var response = await client.GetAsync("/waitlist");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Lakshmi Devi", html);
        Assert.Contains("+91 98765 43210", html);
        Assert.Contains("నేను అంగీకరిస్తున్నాను", html);
        Assert.Contains(fx.Api.Requests, r => r.Path == "admin/v1/waitlist" && r.StaffId == user.Id.ToString() && r.StaffIp == "203.0.113.61");
    }

    [Fact]
    public async Task Reviewers_cannot_open_the_waitlist_or_download_it()
    {
        var (client, _) = await fx.SignedInAsync(StaffRoles.Reviewer);

        var page = await client.GetAsync("/waitlist");
        var csv = await client.GetAsync("/waitlist/export.csv");

        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        Assert.Contains("/account/access-denied", page.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.Redirect, csv.StatusCode);
    }

    [Fact]
    public async Task Admin_can_download_the_csv_through_the_console()
    {
        var csvBytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("created_at_utc,name\n2026-12-02,Lakshmi\n")).ToArray();
        fx.Api.Raw("GET admin/v1/waitlist/export", _ =>
        {
            var r = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(csvBytes) };
            r.Content.Headers.ContentType = new("text/csv") { CharSet = "utf-8" };
            r.Content.Headers.ContentDisposition = new("attachment") { FileName = "waitlist-20261202-1000.csv" };
            return r;
        });
        var (client, user) = await fx.SignedInAsync(StaffRoles.Admin);

        var response = await client.GetAsync("/waitlist/export.csv");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(csvBytes, await response.Content.ReadAsByteArrayAsync());
        Assert.Contains(fx.Api.Requests, r => r.Path == "admin/v1/waitlist/export" && r.StaffId == user.Id.ToString());
    }

    [Fact]
    public async Task Navigation_shows_only_the_tools_for_the_role()
    {
        var (support, _) = await fx.SignedInAsync(StaffRoles.Support);
        var (reviewer, _) = await fx.SignedInAsync(StaffRoles.Reviewer);

        var supportHome = await (await support.GetAsync("/")).Content.ReadAsStringAsync();
        var reviewerHome = await (await reviewer.GetAsync("/")).Content.ReadAsStringAsync();

        Assert.Contains("href=\"/waitlist\"", supportHome);
        Assert.DoesNotContain("href=\"/verification\"", supportHome);
        Assert.Contains("href=\"/verification\"", reviewerHome);
        Assert.DoesNotContain("href=\"/waitlist\"", reviewerHome);
    }
}
