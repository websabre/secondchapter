using System.Net;
using System.Text.Json;
using SecondChapter.Application.Staff;

namespace SecondChapter.Admin.Tests;

[Collection(AdminCollection.Name)]
public class VerificationPagesTests(AdminFixture fx)
{
    private static object Case(Guid id, string status, bool claimedByMe, string contentType = "image/png") => new
    {
        id, memberId = Guid.NewGuid(), memberName = "Lakshmi Devi", gender = "woman", dateOfBirth = "1972-03-05", claim = "widowed",
        status, identityCheck = "human_review", identityAttempts = 2, requiredDocument = "death_certificate", claimedByMe,
        reviewerId = (Guid?)null, reasonCode = (string?)null, messageToMember = (string?)null, appealNote = (string?)null,
        submittedAt = DateTimeOffset.UtcNow, decidedAt = (DateTimeOffset?)null,
        documents = new[] { new { id = DocId, kind = "death_certificate", contentType, sizeBytes = 2048, uploadedAt = DateTimeOffset.UtcNow, available = true, deletionVerifiedAt = (DateTimeOffset?)null } },
        rejectionReasons = new[] { "document_unreadable", "name_mismatch" },
        revocationReasons = new[] { "report", "admin_decision" },
    };

    private static readonly Guid DocId = Guid.NewGuid();

    [Fact]
    public async Task Reviewer_sees_the_queue_oldest_first_from_the_api()
    {
        var id = Guid.NewGuid();
        fx.Api.Json("GET admin/v1/verifications", new
        {
            items = new[] { new { id, memberName = "Lakshmi Devi", claim = "widowed", status = "submitted", identityCheck = "passed", submittedAt = DateTimeOffset.UtcNow, claimedByMe = false, claimedByOther = false } },
            page = 1, pageSize = 50, total = 1,
        });
        var (client, _) = await fx.SignedInAsync(StaffRoles.Reviewer);

        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/verification")).Content.ReadAsStringAsync());

        Assert.Contains("Lakshmi Devi", html);
        Assert.Contains("Widowed", html);
        Assert.Contains($"/verification/{id}", html);
    }

    [Fact]
    public async Task Support_cannot_open_the_verification_queue()
    {
        var (client, _) = await fx.SignedInAsync(StaffRoles.Support);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/verification")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync($"/verification/{Guid.NewGuid()}/documents/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Documents_show_only_after_claiming_and_are_served_without_caching()
    {
        var id = Guid.NewGuid();
        fx.Api.Json($"GET admin/v1/verifications/{id}", Case(id, "submitted", claimedByMe: false));
        var (client, user) = await fx.SignedInAsync(StaffRoles.Reviewer);

        var before = await (await client.GetAsync($"/verification/{id}")).Content.ReadAsStringAsync();
        Assert.DoesNotContain($"/documents/{DocId}", before);
        Assert.Contains("data-testid=\"claim\"", before);

        fx.Api.Json($"GET admin/v1/verifications/{id}", Case(id, "in_review", claimedByMe: true));
        fx.Api.Json($"GET admin/v1/verifications/{id}/documents/{DocId}/ocr", Array.Empty<object>());
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1];
        fx.Api.Raw($"GET admin/v1/verifications/{id}/documents/{DocId}", _ =>
        {
            var r = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(png) };
            r.Content.Headers.ContentType = new("image/png");
            return r;
        });

        var after = await (await client.GetAsync($"/verification/{id}")).Content.ReadAsStringAsync();
        Assert.Contains($"src=\"/verification/{id}/documents/{DocId}\"", after);

        var doc = await client.GetAsync($"/verification/{id}/documents/{DocId}");
        Assert.Equal(png, await doc.Content.ReadAsByteArrayAsync());
        Assert.Equal("no-store", doc.Headers.CacheControl?.ToString());
        Assert.Contains("sandbox", doc.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains(fx.Api.Requests, r => r.Path == $"admin/v1/verifications/{id}/documents/{DocId}" && r.StaffId == user.Id.ToString());
    }

    [Fact]
    public async Task Claim_and_reject_post_to_the_api_with_the_reviewer_and_reason()
    {
        var id = Guid.NewGuid();
        fx.Api.Json($"GET admin/v1/verifications/{id}", Case(id, "submitted", claimedByMe: false));
        fx.Api.Json($"POST admin/v1/verifications/{id}/claim", new { status = "in_review" });
        fx.Api.Json($"POST admin/v1/verifications/{id}/reject", new { status = "rejected" });
        var (client, user) = await fx.SignedInAsync(StaffRoles.Reviewer);

        var claim = await AdminFixture.PostBlazorFormAsync(client, $"/verification/{id}", "claim", []);
        Assert.Equal(HttpStatusCode.Redirect, claim.StatusCode);
        Assert.Contains(fx.Api.Requests, r => r.Method == "POST" && r.Path == $"admin/v1/verifications/{id}/claim" && r.StaffId == user.Id.ToString());

        fx.Api.Json($"GET admin/v1/verifications/{id}", Case(id, "in_review", claimedByMe: true));
        fx.Api.Json($"GET admin/v1/verifications/{id}/documents/{DocId}/ocr", Array.Empty<object>());
        var reject = await AdminFixture.PostBlazorFormAsync(client, $"/verification/{id}", "reject",
            new() { ["RejectReason"] = "name_mismatch", ["RejectMessage"] = "Please send the decree with your current name." });
        Assert.Equal(HttpStatusCode.Redirect, reject.StatusCode);
        var sent = fx.Api.Requests.Last(r => r.Path == $"admin/v1/verifications/{id}/reject");
        using var body = JsonDocument.Parse(sent.Body!);
        Assert.Equal("name_mismatch", body.RootElement.GetProperty("reason").GetString());
        Assert.Equal("Please send the decree with your current name.", body.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Api_errors_are_shown_in_plain_words()
    {
        var id = Guid.NewGuid();
        fx.Api.Json($"GET admin/v1/verifications/{id}", Case(id, "in_review", claimedByMe: true));
        fx.Api.Json($"GET admin/v1/verifications/{id}/documents/{DocId}/ocr", Array.Empty<object>());
        fx.Api.Json($"POST admin/v1/verifications/{id}/approve", new { code = "conflict" }, HttpStatusCode.Conflict);
        var (client, _) = await fx.SignedInAsync(StaffRoles.Reviewer);

        var response = await AdminFixture.PostBlazorFormAsync(client, $"/verification/{id}", "approve", []);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Someone else changed this case", await response.Content.ReadAsStringAsync());
    }
}
