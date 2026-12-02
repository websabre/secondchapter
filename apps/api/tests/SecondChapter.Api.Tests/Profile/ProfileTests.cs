using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using SecondChapter.Api.Tests.Auth;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Application.Staff;
using SkiaSharp;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Profile;

/// <summary>M4 checkpoint: a rejected photo shows its reason and how to fix or appeal; sensitive fields stay hidden until the right rung.</summary>
[Collection(ApiCollection.Name)]
public class ProfileTests(ApiFixture fixture)
{
    private static readonly Dictionary<string, string> NoCooldown = new() { ["Otp:ResendCooldownSeconds"] = "0" };

    public static object FullCard => new
    {
        maritalStatus = "widowed", children = 2, childrenLiveWith = "with_me", livingArrangement = "with_children",
        obligations = "from_10k_to_25k", relocation = "within_state", nonNegotiables = new[] { "accepts_my_children", "no_smoking" },
    };

    /// <summary>A real JPEG with an EXIF block carrying a fake GPS marker string.</summary>
    public static byte[] JpegWithExif(string marker = "GPS-LAT-17.3850")
    {
        using var bitmap = new SKBitmap(400, 500);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.SkyBlue);
            using var paint = new SKPaint { Color = SKColors.DarkRed };
            canvas.DrawCircle(200, 220, 120, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 90).ToArray();
        var payload = Encoding.ASCII.GetBytes("Exif\0\0" + marker);
        var app1 = new byte[] { 0xFF, 0xE1, (byte)((payload.Length + 2) >> 8), (byte)((payload.Length + 2) & 0xFF) }.Concat(payload);
        return jpeg.Take(2).Concat(app1).Concat(jpeg.Skip(2)).ToArray();
    }

    public static async Task<JsonElement> UploadPhotoAsync(AuthTestClient m, byte[] bytes)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "file", "p.jpg");
        var r = await m.Http.PostAsync("/v1/me/profile/photos", form);
        return await Json(r);
    }

    [Fact]
    public async Task Required_fields_are_enforced_and_the_profile_reports_what_is_missing()
    {
        await using var factory = fixture.CreateFactory(settings: NoCooldown);
        var m = new AuthTestClient(factory);
        await m.OnboardAsync();

        var empty = await m.Http.GetFromJsonAsync<JsonElement>("/v1/me/profile");
        Assert.False(empty.GetProperty("complete").GetBoolean());
        Assert.Contains("details", empty.GetProperty("missing").EnumerateArray().Select(x => x.GetString()));

        Assert.Equal("validation_failed", await CodeOf(await m.Http.PutAsJsonAsync("/v1/me/profile/chapter-card",
            new { maritalStatus = "divorced", children = 1, livingArrangement = "alone", relocation = "willing" }))); // children need custody
        Assert.Equal("validation_failed", await CodeOf(await m.Http.PutAsJsonAsync("/v1/me/profile/details",
            new { city = "mumbai", languages = new[] { "te" } })));

        (await m.Http.PutAsJsonAsync("/v1/me/profile/details", new { familyName = "Kothapalli", city = "visakhapatnam", languages = new[] { "te", "en" }, community = "" })).EnsureSuccessStatusCode();
        var done = await Json(await m.Http.PutAsJsonAsync("/v1/me/profile/chapter-card", FullCard));
        Assert.True(done.GetProperty("complete").GetBoolean());
    }

    [Fact]
    public async Task Sensitive_fields_stay_hidden_until_the_right_rung_opens()
    {
        await using var factory = fixture.CreateFactory(settings: NoCooldown);
        var m = new AuthTestClient(factory);
        await m.OnboardAsync();
        await m.Http.PutAsJsonAsync("/v1/me/profile/details", new { familyName = "Kothapalli", city = "hyderabad", languages = new[] { "te" }, community = "Example Community" });
        await m.Http.PutAsJsonAsync("/v1/me/profile/chapter-card", FullCard);
        await m.Http.PutAsJsonAsync("/v1/me/profile/one-line", new { text = "I love old Telugu songs and long walks." });
        // The member moves relocation from the card to rung 3.
        (await m.Http.PutAsJsonAsync("/v1/me/profile/visibility", new Dictionary<string, int> { ["relocation"] = 3 })).EnsureSuccessStatusCode();

        async Task<(HashSet<string> Fields, JsonElement Card)> At(int rung)
        {
            var card = await m.Http.GetFromJsonAsync<JsonElement>($"/v1/me/profile/preview?rung={rung}");
            return (card.GetProperty("fields").EnumerateArray().Select(f => f.GetProperty("field").GetString()!).ToHashSet(), card);
        }

        var (card0, c0) = await At(0);
        Assert.Equal(["children", "marital_status", "one_line"], card0.Order().ToList());
        Assert.True(c0.GetProperty("familyName").ValueKind == JsonValueKind.Null);
        Assert.True(c0.GetProperty("phone").ValueKind == JsonValueKind.Null);
        Assert.True(c0.GetProperty("community").ValueKind == JsonValueKind.Null);

        var (card2, _) = await At(2);
        Assert.DoesNotContain("relocation", card2);
        Assert.DoesNotContain("children_live_with", card2);
        Assert.DoesNotContain("obligations", card2);

        var (card3, c3) = await At(3);
        Assert.Contains("relocation", card3);
        Assert.DoesNotContain("obligations", card3);
        Assert.Equal("Kothapalli", c3.GetProperty("familyName").GetString());
        Assert.StartsWith("+91 ", c3.GetProperty("phone").GetString());

        var (card4, c4) = await At(4);
        Assert.Contains("obligations", card4);
        Assert.Contains("non_negotiables", card4);
        Assert.Contains("children_live_with", card4);
        Assert.Equal("example community", c4.GetProperty("community").GetString());

        Assert.Equal("validation_failed", await CodeOf(await m.Http.PutAsJsonAsync("/v1/me/profile/visibility", new Dictionary<string, int> { ["marital_status"] = 2 })));
    }

    [Fact]
    public async Task Rejected_photo_shows_its_reason_and_can_be_appealed_then_approved()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0, settings: NoCooldown);
        var m = new AuthTestClient(factory);
        await m.OnboardAsync();
        var uploaded = await UploadPhotoAsync(m, JpegWithExif());
        var photo = uploaded.GetProperty("photos")[0];
        Assert.Equal("pending", photo.GetProperty("status").GetString());
        var photoId = photo.GetProperty("id").GetGuid();

        // Not visible to others while pending, even at the clear-photo rung.
        Assert.Empty((await m.Http.GetFromJsonAsync<JsonElement>("/v1/me/profile/preview?rung=2")).GetProperty("photos").EnumerateArray());

        var support = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Support), "203.0.113.40");
        var queue = await support.GetFromJsonAsync<JsonElement>("/admin/v1/moderation/photos");
        Assert.Contains(queue.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetGuid() == photoId);
        Assert.Equal(HttpStatusCode.OK, (await support.GetAsync($"/admin/v1/moderation/photos/{photoId}/image")).StatusCode);
        Assert.Equal("invalid_reason", await CodeOf(await support.PostAsJsonAsync($"/admin/v1/moderation/photos/{photoId}/decide", new { approve = false, reason = "ugly" })));
        (await support.PostAsJsonAsync($"/admin/v1/moderation/photos/{photoId}/decide", new { approve = false, reason = "no_clear_face" })).EnsureSuccessStatusCode();

        var mine = await m.Http.GetFromJsonAsync<JsonElement>("/v1/me/profile");
        Assert.Equal("rejected", mine.GetProperty("photos")[0].GetProperty("status").GetString());
        Assert.Equal("no_clear_face", mine.GetProperty("photos")[0].GetProperty("reasonCode").GetString());

        var appealed = await Json(await m.Http.PostAsJsonAsync($"/v1/me/profile/photos/{photoId}/appeal", new { note = "It is me, in good light." }));
        Assert.Equal("appealed", appealed.GetProperty("photos")[0].GetProperty("status").GetString());
        (await support.PostAsJsonAsync($"/admin/v1/moderation/photos/{photoId}/decide", new { approve = true })).EnsureSuccessStatusCode();

        var preview1 = await m.Http.GetFromJsonAsync<JsonElement>("/v1/me/profile/preview?rung=1");
        Assert.Equal("blurred", preview1.GetProperty("photos")[0].GetProperty("variant").GetString());
        Assert.Equal("clear", (await m.Http.GetFromJsonAsync<JsonElement>("/v1/me/profile/preview?rung=2")).GetProperty("photos")[0].GetProperty("variant").GetString());
        Assert.Contains(await fixture.AuditAsync("moderation.photo.rejected"), a => a.Entry.Detail == "reason=no_clear_face" && a.Ip == "203.0.113.40");

        var reviewer = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Reviewer));
        Assert.Equal(HttpStatusCode.Forbidden, (await reviewer.GetAsync("/admin/v1/moderation/photos")).StatusCode);
    }

    [Fact]
    public async Task Photos_are_stored_without_location_metadata_and_blurred_for_rung_one()
    {
        await using var factory = fixture.CreateFactory(settings: NoCooldown);
        var m = new AuthTestClient(factory);
        await m.OnboardAsync();
        var id = (await UploadPhotoAsync(m, JpegWithExif("GPS-SECRET-PLACE")))
            .GetProperty("photos")[0].GetProperty("id").GetGuid();

        var clear = await (await m.Http.GetAsync($"/v1/me/profile/photos/{id}")).Content.ReadAsByteArrayAsync();
        var blurred = await (await m.Http.GetAsync($"/v1/me/profile/photos/{id}?variant=blurred")).Content.ReadAsByteArrayAsync();

        Assert.Equal(0xFF, clear[0]);
        Assert.DoesNotContain("GPS-SECRET-PLACE", Encoding.ASCII.GetString(clear));
        Assert.DoesNotContain("Exif", Encoding.ASCII.GetString(clear));
        Assert.NotEqual(clear, blurred);
    }

    [Fact]
    public async Task One_line_with_contact_details_is_rejected_with_a_reason_and_can_be_fixed_or_appealed()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0, settings: NoCooldown);
        var m = new AuthTestClient(factory);
        await m.OnboardAsync();

        var rejected = await Json(await m.Http.PutAsJsonAsync("/v1/me/profile/one-line", new { text = "Pay me at lakshmi@okaxis or call 98765 43210" }));
        Assert.Equal("rejected", rejected.GetProperty("oneLine").GetProperty("status").GetString());
        Assert.Equal("contact_details", rejected.GetProperty("oneLine").GetProperty("reasonCode").GetString());
        Assert.DoesNotContain(
            (await m.Http.GetFromJsonAsync<JsonElement>("/v1/me/profile/preview?rung=4")).GetProperty("fields").EnumerateArray(),
            f => f.GetProperty("field").GetString() == "one_line");

        // Appeal goes to a person.
        await m.Http.PostAsJsonAsync("/v1/me/profile/one-line/appeal", new { note = "It's my email for work." });
        var support = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Support));
        var texts = await support.GetFromJsonAsync<JsonElement>("/admin/v1/moderation/texts");
        Assert.Contains(texts.EnumerateArray(), t => t.GetProperty("memberId").GetGuid() == m.MemberId);
        (await support.PostAsJsonAsync($"/admin/v1/moderation/texts/{m.MemberId}/decide", new { approve = false, reason = "contact_details" })).EnsureSuccessStatusCode();

        // Fixing it publishes it straight away.
        var fixedLine = await Json(await m.Http.PutAsJsonAsync("/v1/me/profile/one-line", new { text = "Teacher, mother of two, loves gardening." }));
        Assert.Equal("approved", fixedLine.GetProperty("oneLine").GetProperty("status").GetString());
    }

    [Fact]
    public async Task Photos_can_be_reordered_deleted_from_storage_and_are_capped_at_six()
    {
        await using var factory = fixture.CreateFactory(settings: NoCooldown);
        var m = new AuthTestClient(factory);
        await m.OnboardAsync();
        JsonElement last = default;
        for (var i = 0; i < 6; i++)
        {
            last = await UploadPhotoAsync(m, JpegWithExif());
        }

        Assert.Equal("validation_failed", (await UploadPhotoAsync(m, JpegWithExif())).GetProperty("code").GetString());
        var ids = last.GetProperty("photos").EnumerateArray().Select(p => p.GetProperty("id").GetGuid()).ToArray();
        var reordered = await Json(await m.Http.PutAsJsonAsync("/v1/me/profile/photos/order", new { photoIds = ids.Reverse().ToArray() }));
        Assert.Equal(ids[^1], reordered.GetProperty("photos")[0].GetProperty("id").GetGuid());

        var deleted = await Json(await m.Http.DeleteAsync($"/v1/me/profile/photos/{ids[0]}"));
        Assert.Equal(5, deleted.GetProperty("photos").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await m.Http.GetAsync($"/v1/me/profile/photos/{ids[0]}")).StatusCode);
        Assert.Contains(await fixture.AuditAsync("photo.deleted"), a => a.Entry.Target == $"photo:{ids[0]}" && a.Entry.Detail == "verified=true");
    }

    [Fact]
    public async Task Non_images_are_refused()
    {
        await using var factory = fixture.CreateFactory(settings: NoCooldown);
        var m = new AuthTestClient(factory);
        await m.OnboardAsync();
        Assert.Equal("invalid_document", (await UploadPhotoAsync(m, Encoding.ASCII.GetBytes("%PDF-1.4 not a photo"))).GetProperty("code").GetString());
    }
}
