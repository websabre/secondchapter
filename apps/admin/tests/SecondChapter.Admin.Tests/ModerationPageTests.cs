using System.Net;
using System.Text.Json;
using SecondChapter.Application.Staff;

namespace SecondChapter.Admin.Tests;

[Collection(AdminCollection.Name)]
public class ModerationPageTests(AdminFixture fx)
{
    [Fact]
    public async Task Support_sees_waiting_photos_and_a_rejection_sends_the_reason()
    {
        var photoId = Guid.NewGuid();
        fx.Api.Json("GET admin/v1/moderation/photos", new
        {
            items = new[] { new { id = photoId, memberId = Guid.NewGuid(), memberName = "Lakshmi Devi", status = "appealed", reasonCode = "no_clear_face", appealNote = "It is me.", createdAt = DateTimeOffset.UtcNow } },
            page = 1, pageSize = 50, total = 1,
        });
        fx.Api.Json("GET admin/v1/moderation/texts", Array.Empty<object>());
        fx.Api.Json($"POST admin/v1/moderation/photos/{photoId}/decide", new { status = "rejected" });
        var (client, user) = await fx.SignedInAsync(StaffRoles.Support);

        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/moderation")).Content.ReadAsStringAsync());
        Assert.Contains("Lakshmi Devi", html);
        Assert.Contains($"src=\"/moderation/photos/{photoId}\"", html);
        Assert.Contains("It is me.", html);

        var post = await AdminFixture.PostBlazorFormAsync(client, "/moderation", $"reject-{photoId}",
            new() { ["PhotoId"] = photoId.ToString(), ["Reason"] = "group_photo" });
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var sent = fx.Api.Requests.Last(r => r.Path == $"admin/v1/moderation/photos/{photoId}/decide");
        using var body = JsonDocument.Parse(sent.Body!);
        Assert.False(body.RootElement.GetProperty("approve").GetBoolean());
        Assert.Equal("group_photo", body.RootElement.GetProperty("reason").GetString());
        Assert.Equal(user.Id.ToString(), sent.StaffId);
    }

    [Fact]
    public async Task Reviewers_cannot_moderate()
    {
        var (client, _) = await fx.SignedInAsync(StaffRoles.Reviewer);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/moderation")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync($"/moderation/photos/{Guid.NewGuid()}")).StatusCode);
    }
}
